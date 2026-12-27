import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter/services.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

import 'pc/client.dart';
import 'pc/control.dart';
import 'pc/control_channel.dart';
import 'pc/layout.dart';
import 'pc/shortcuts.dart';
import 'screens/filters.dart' show AppSort, appTypes;
import 'pc/network.dart' as network;

enum PcLink { loading, unpaired, connecting, online, signedOut, paused, offline }

abstract class PcStorage {
  Future<String?> read();
  Future<void> write(String? value);

  /// How the drawer is sorted and filtered, and what was started last. Nothing secret, but kept beside the pairing.
  Future<String?> readPrefs() async => null;
  Future<void> writePrefs(String value) async {}
}

/// Holds the pairing, including its token, encrypted by Android.
class SecureStorage implements PcStorage {
  static const _key = 'pc';
  final _storage = const FlutterSecureStorage();
  @override
  Future<String?> read() => _storage.read(key: _key);
  @override
  Future<void> write(String? value) => value == null ? _storage.delete(key: _key) : _storage.write(key: _key, value: value);
  @override
  Future<String?> readPrefs() => _storage.read(key: 'prefs');
  @override
  Future<void> writePrefs(String value) => _storage.write(key: 'prefs', value: value);
}

typedef Connector = PcApi Function(PairedPc pc, String host);

class AppState extends ChangeNotifier {
  AppState({PcStorage? storage, Connector? connector, Future<List<String>> Function(String id)? discover, this.settle = const Duration(milliseconds: 1500)})
      : _storage = storage ?? SecureStorage(),
        _connector = connector ?? ((pc, host) => PinnedClient(host: host, port: pc.port, pin: pc.pin, token: pc.token)),
        _discover = discover ?? network.discover;

  /// How long after an action to reload the list.
  final Duration settle;

  final PcStorage _storage;
  final Connector _connector;
  final Future<List<String>> Function(String id) _discover;

  PcLink link = PcLink.loading;
  PairedPc? pc;
  List<PcApp> apps = const [];
  List<PcGroup> groups = const [];

  /// The shortcut bar on the Control screen, as set on the PC. An older PC sends none, and gets the usual ones.
  List<Shortcut> shortcuts = defaultShortcuts;

  /// The Control screen's grid, as arranged on the PC.
  ControlLayout layout = ControlLayout.original;

  /// The drawer's sort and type choice, and when each app was last started from this phone.
  AppSort sort = AppSort.az;
  String typeFilter = 'any';
  final Map<String, int> recent = {};

  /// How the Control screen behaves: speed, protection against stray touches, haptics, shortcuts.
  ControlPrefs control = const ControlPrefs();

  /// Groups being started or closed now.
  final Set<String> busyGroups = {};

  /// The PC's mark for its lists as last loaded.
  String? _revision;

  /// The apps of [group] that the PC lists, in the group's order.
  List<PcApp> appsOf(PcGroup group) {
    final byId = {for (final a in apps) a.id: a};
    return [for (final id in group.appIds) ?byId[id]];
  }

  /// Why the phone is not paired, when there is something to say.
  String? notice;

  PcApi? _api;
  Future<void>? _refreshing;
  final Map<String, Future<Uint8List?>> _icons = {};

  Future<void> _loadPrefs() async {
    try {
      final text = await _storage.readPrefs();
      if (text == null) return;
      final j = jsonDecode(text) as Map<String, dynamic>;
      sort = AppSort.values.asNameMap()[j['sort']] ?? AppSort.az;
      final type = j['type'];
      typeFilter = type is String && appTypes.containsKey(type) ? type : 'any';
      control = ControlPrefs.fromJson(j['control']);
      recent
        ..clear()
        ..addAll({for (final e in (j['recent'] as Map<String, dynamic>? ?? {}).entries) e.key: (e.value as num).toInt()});
    } on Object {
      // Preferences are a convenience: start from the defaults.
    }
  }

  Future<void> _savePrefs() async {
    // Only the newest 200, so the list cannot grow without end.
    final newest = (recent.entries.toList()..sort((a, b) => b.value.compareTo(a.value))).take(200);
    try {
      await _storage.writePrefs(jsonEncode({'sort': sort.name, 'type': typeFilter, 'control': control.toJson(), 'recent': {for (final e in newest) e.key: e.value}}));
    } on Object {
      // Not saved; the choice still applies until the app closes.
    }
  }

  Future<void> setView({AppSort? sort, String? type}) async {
    if (sort != null) this.sort = sort;
    if (type != null && appTypes.containsKey(type)) typeFilter = type;
    notifyListeners();
    await _savePrefs();
  }

  Future<void> setControl(ControlPrefs prefs) async {
    control = prefs;
    notifyListeners();
    await _savePrefs();
  }

  /// Opens the Control connection. Throws [PcError] with words for the person when it cannot.
  Future<ControlChannel> openControl() async {
    final api = _api;
    if (api == null || link != PcLink.online) throw PcError(0, 'offline', 'The PC is not connected.');
    return api.openControl();
  }

  Future<void> load() async {
    await _loadPrefs();
    try {
      final saved = await _storage.read();
      if (saved != null) pc = PairedPc.fromJson(jsonDecode(saved) as Map<String, dynamic>);
    } on Object catch (e) {
      // The type or platform code only: the message of other errors could quote the saved token.
      debugPrint('Could not load the pairing: ${e is PlatformException ? '${e.code} ${e.message}' : e.runtimeType}');
      notice = 'The saved pairing could not be read. Pair again.';
    }
    if (pc == null) {
      link = PcLink.unpaired;
      notifyListeners();
    } else {
      await refresh();
    }
  }

  /// Throws [PcError] with a message to show.
  Future<void> pair(PairingCode code) async {
    final paired = await PinnedClient.pair(code, 'Android phone');
    await adopt(paired);
  }

  @visibleForTesting
  Future<void> adopt(PairedPc paired) async {
    pc = paired;
    notice = null;
    await _storage.write(jsonEncode(paired.toJson()));
    await refresh();
  }

  /// Connects and reloads the app list. Calls made while one is running share its result.
  Future<void> refresh() => _refreshing ??= _refresh().whenComplete(() => _refreshing = null);

  Future<void> _refresh() async {
    final current = pc;
    if (current == null) return;
    if (link != PcLink.online) {
      link = PcLink.connecting;
      notifyListeners();
    }
    var result = await _tryHosts(current, current.hosts);
    if (result == null) {
      // The PC's address may have changed.
      try {
        final found = await _discover(current.id);
        result = await _tryHosts(current, found);
      } on Object {
        // Discovery is unavailable on this network.
      }
    }
    if (pc?.id != current.id) return; // forgotten meanwhile
    link = result ?? PcLink.offline;
    notifyListeners();
  }

  Future<PcLink?> _tryHosts(PairedPc current, List<String> hosts) async {
    for (final host in hosts) {
      final api = _connector(current, host);
      try {
        final session = await api.session();
        var list = const <PcApp>[];
        var made = const <PcGroup>[];
        var keys = defaultShortcuts;
        var grid = ControlLayout.original;
        String? revision;
        if (session != 'signedOut') {
          // The mark first: a change made while loading then shows as a new one.
          (_, _, revision) = await api.activity();
          list = await api.apps();
          made = await api.groups();
          try {
            keys = await api.shortcuts();
          } on PcError catch (e) {
            if (e.status != 404) rethrow;   // an older PC that has no shortcuts to send
          }
          try {
            grid = await api.layout();
          } on PcError catch (e) {
            if (e.status != 404) rethrow;   // an older PC: the original screen
          }
        }
        _api?.close();
        _api = api;
        apps = list;
        groups = made;
        shortcuts = keys;
        layout = grid;
        _revision = revision;
        if (current.hosts.first != host) {
          pc = current.preferring(host);
          await _storage.write(jsonEncode(pc!.toJson()));
        }
        return session == 'signedOut' ? PcLink.signedOut : PcLink.online;
      } on PcError catch (e) {
        api.close();
        if (e.status == 401) {
          await forget(notice: 'This phone was removed on the PC. Pair again.');
          return PcLink.unpaired;
        }
        if (e.code == 'notSignedIn') return PcLink.signedOut;
        if (e.code == 'paused') return PcLink.paused;
      } on IOException {
        api.close();
      } on TimeoutException {
        api.close();
      } on FormatException {
        api.close();
      }
    }
    return null;
  }

  /// How often the open apps are checked while the app is on screen.
  static const watchEvery = Duration(seconds: 2);
  Timer? _watch;
  bool _checking = false;

  /// Keeps the running dots current while [on]. Off when the app is not on screen, so the PC is left alone.
  void watch(bool on) {
    if (!on) {
      _watch?.cancel();
      _watch = null;
    } else {
      _watch ??= Timer.periodic(watchEvery, (_) => checkRunning());
    }
  }

  @visibleForTesting
  Future<void> checkRunning() async {
    final api = _api;
    if (_checking || api == null || link != PcLink.online) return;
    _checking = true;
    try {
      final (open, tray, revision) = await api.activity();
      // Something was added, hidden, pinned or grouped on the PC: load the lists again.
      if (revision != _revision) return await refresh();
      if (apps.every((a) => a.running == open.contains(a.id) && a.background == tray.contains(a.id))) return;
      apps = [for (final a in apps) a.withActivity(running: open.contains(a.id), background: tray.contains(a.id))];
      notifyListeners();
    } on Object {
      // It stopped answering, or says why (paused, signed out, removed): a full refresh sorts that out.
      unawaited(refresh());
    } finally {
      _checking = false;
    }
  }

  /// Fetched once per icon version and kept in memory only.
  Future<Uint8List?> icon(PcApp app) {
    if (app.iconHash.isEmpty || _api == null) return Future.value();
    final key = '${app.id}:${app.iconHash}';
    return _icons[key] ??= _api!.icon(app.id).then<Uint8List?>((b) => b).catchError((Object _) {
      _icons.remove(key); // try again next time
      return null;
    });
  }

  Future<String> start(PcApp app) async {
    final result = await _act((api) => api.start(app.id));
    // Only an app that really opened counts as used; a failed tap does not.
    if (result == 'started' || result == 'focused') {
      recent[app.id] = DateTime.now().millisecondsSinceEpoch;
      unawaited(_savePrefs());
    }
    return result;
  }

  Future<String> closeApp(PcApp app, {bool force = false}) => _act((api) => api.closeApp(app.id, force: force));

  Future<Panel> panel(PcApp app) async {
    final api = _api;
    if (api == null || link != PcLink.online) throw PcError(0, 'offline', 'The PC is not connected.');
    try {
      return await api.panel(app.id);
    } on PcError {
      rethrow;
    } on Object {
      throw PcError(0, 'unreachable', 'Could not reach the PC.');
    }
  }

  Future<(String, String?)> act(PcApp app, String actionId) => _act((api) => api.act(app.id, actionId));

  Future<List<GroupResult>> runGroup(PcGroup group, {bool close = false}) async {
    if (!busyGroups.add(group.id)) throw PcError(409, 'busy', 'That group is already being started or closed.');
    notifyListeners();
    try {
      return await _act((api) => api.runGroup(group.id, close: close));
    } finally {
      busyGroups.remove(group.id);
      notifyListeners();
    }
  }

  Future<void> power(String action) => _act((api) => api.power(action));

  Future<void> setPinned(PcApp app, bool pinned) => _act((api) => api.setPinned(app.id, pinned));

  /// Runs an action on the PC and then reloads, so running dots and pins match it. Throws [PcError] with a message.
  Future<T> _act<T>(Future<T> Function(PcApi api) action) async {
    final api = _api;
    if (api == null || link != PcLink.online) throw PcError(0, 'offline', 'The PC is not connected.');
    try {
      final result = await action(api);
      unawaited(_reload());
      return result;
    } on PcError {
      rethrow;
    } on Object {
      unawaited(refresh());
      throw PcError(0, 'unreachable', 'Could not reach the PC.');
    }
  }

  Future<void> _reload() async {
    // A starting app needs a moment before its window exists.
    await Future<void>.delayed(settle);
    await refresh();
  }

  /// Wake-on-LAN. It reaches a PC that is hibernating or off, if its firmware allows; not one in Modern Standby.
  Future<void> wake() async {
    if (pc != null) await network.wake(pc!.mac, pc!.hosts);
  }

  Future<void> forget({String? notice}) async {
    this.notice = notice;
    pc = null;
    apps = const [];
    groups = const [];
    shortcuts = defaultShortcuts;
    layout = ControlLayout.original;
    _revision = null;
    recent.clear();
    _icons.clear();
    _api?.close();
    _api = null;
    await _storage.write(null);
    link = PcLink.unpaired;
    notifyListeners();
  }
}
