/// Talks to the PC (docs/protocol.md). Plain Dart, so tool/e2e.dart can run it against the real service.
library;

import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';

import 'control_channel.dart';
import 'layout.dart';
import 'shortcuts.dart';

/// What the QR code on the PC carries.
class PairingCode {
  PairingCode({required this.id, required this.name, required this.hosts, required this.port, required this.pin, required this.secret, required this.mac});

  final String id, name, pin, secret;
  final List<String> hosts, mac;
  final int port;

  /// Null when the text is not a Quick Starts code.
  static PairingCode? tryParse(String text) {
    try {
      final j = jsonDecode(text.trim()) as Map<String, dynamic>;
      if (j['v'] != 1) return null;
      final code = PairingCode(
        id: j['id'] as String,
        name: j['name'] as String,
        hosts: (j['hosts'] as List).cast<String>(),
        port: j['port'] as int,
        pin: j['pin'] as String,
        secret: j['secret'] as String,
        mac: (j['mac'] as List).cast<String>(),
      );
      return code.hosts.isEmpty ? null : code;
    } on Object {
      return null;
    }
  }
}

/// The PC this phone is paired with.
class PairedPc {
  PairedPc({required this.id, required this.name, required this.hosts, required this.port, required this.pin, required this.token, required this.mac});

  final String id, name, pin, token;
  final List<String> hosts, mac;
  final int port;

  /// The same PC with [host] tried first.
  PairedPc preferring(String host) => PairedPc(
      id: id, name: name, port: port, pin: pin, token: token, mac: mac, hosts: [host, ...hosts.where((h) => h != host)].take(6).toList());

  Map<String, dynamic> toJson() => {'id': id, 'name': name, 'hosts': hosts, 'port': port, 'pin': pin, 'token': token, 'mac': mac};

  static PairedPc fromJson(Map<String, dynamic> j) => PairedPc(
        id: j['id'] as String,
        name: j['name'] as String,
        hosts: (j['hosts'] as List).cast<String>(),
        port: j['port'] as int,
        pin: j['pin'] as String,
        token: j['token'] as String,
        mac: (j['mac'] as List).cast<String>(),
      );
}

class PcApp {
  const PcApp(
      {required this.id,
      required this.name,
      required this.kind,
      required this.iconHash,
      this.pinned = false,
      this.running = false,
      this.hasPanel = false,
      this.category = 'other',
      this.added = 0,
      this.lastUsed = 0,
      this.background = false});
  final String id, name, kind, iconHash;
  final bool pinned, running, hasPanel;

  /// Running with no window, such as an app in the tray. (Unknown from an older PC: false.)
  final bool background;

  /// When the app was added and when the PC last saw it used, in Unix seconds; 0 when unknown or never.
  final int added, lastUsed;

  /// Open with a window, or running in the tray: what the Open filter lists.
  bool get isOpen => running || background;

  /// What sort of app it is ("games", "browsers", ...), as the PC works it out; "other" when unknown or from an older PC.
  final String category;

  PcApp withActivity({required bool running, required bool background}) => PcApp(
      id: id, name: name, kind: kind, iconHash: iconHash, pinned: pinned, running: running, hasPanel: hasPanel, category: category,
      added: added, lastUsed: lastUsed, background: background);

  PcApp withRunning(bool value) => withActivity(running: value, background: background);

  static PcApp fromJson(Map<String, dynamic> j) => PcApp(
        id: j['id'] as String,
        name: j['name'] as String,
        kind: j['kind'] as String,
        iconHash: j['iconHash'] as String,
        pinned: j['pinned'] == true,
        running: j['running'] == true,
        hasPanel: j['hasPanel'] == true,
        category: j['category'] as String? ?? 'other',
        added: (j['added'] as num?)?.toInt() ?? 0,
        lastUsed: (j['lastUsed'] as num?)?.toInt() ?? 0,
        background: j['background'] == true,
      );
}

/// Apps the PC starts or closes together.
class PcGroup {
  const PcGroup({required this.id, required this.name, required this.appIds});
  final String id, name;
  final List<String> appIds;

  static PcGroup fromJson(Map<String, dynamic> j) =>
      PcGroup(id: j['id'] as String, name: j['name'] as String, appIds: (j['appIds'] as List).cast<String>());
}

/// What happened to one app of a group.
class GroupResult {
  const GroupResult({required this.name, required this.result, this.message});
  final String name, result;
  final String? message;

  static GroupResult fromJson(Map<String, dynamic> j) =>
      GroupResult(name: j['name'] as String, result: j['result'] as String, message: j['message'] as String?);
}

/// The version of panels this app can draw.
const panelVersion = 1;

/// Choices a plugin on the PC offers for one app.
class Panel {
  const Panel({required this.title, required this.items, this.text, this.fallback});
  final String title;
  final String? text, fallback;
  final List<PanelItem> items;

  static Panel fromJson(Map<String, dynamic> j) => Panel(
        title: j['title'] as String,
        text: j['text'] as String?,
        fallback: j['fallback'] as String?,
        items: (j['items'] as List).map((e) => PanelItem.fromJson(e as Map<String, dynamic>)).toList(),
      );
}

class PanelItem {
  const PanelItem({required this.type, this.id, this.label, this.detail, this.confirm, this.text, this.current = false});

  /// "choice", "button", "toggle" or "message"; anything else is newer than this app.
  final String type;
  final String? id, label, detail, confirm, text;
  final bool current;

  static PanelItem fromJson(Map<String, dynamic> j) => PanelItem(
        type: j['type'] as String,
        id: j['id'] as String?,
        label: j['label'] as String?,
        detail: j['detail'] as String?,
        confirm: j['confirm'] as String?,
        text: j['text'] as String?,
        current: j['current'] == true,
      );
}

/// The PC answered with an error. [message] is written for the person using the phone.
class PcError implements Exception {
  PcError(this.status, this.code, this.message);
  final int status;
  final String code, message;
  @override
  String toString() => message;
}

abstract class PcApi {
  /// "active", "locked" or "signedOut".
  Future<String> session();
  Future<List<PcApp>> apps();
  Future<Uint8List> icon(String id);

  /// Ids of the apps with a window on the PC, and a mark that changes when the PC's lists do.
  /// Cheap: it is asked every few seconds.
  Future<(Set<String>, String?)> running();

  /// Like [running], and also the apps running with no window (the tray). An older PC has no such list: the second set is empty.
  Future<(Set<String>, Set<String>, String?)> activity();

  Future<List<PcGroup>> groups();

  /// The shortcuts the user set on the PC. An older PC has none to send: throws [PcError] with status 404.
  Future<List<Shortcut>> shortcuts();

  /// How the user laid out the Control screen on the PC. An older PC has none: throws [PcError] with status 404.
  Future<ControlLayout> layout();

  /// Starts the group's apps in order, or closes them all.
  Future<List<GroupResult>> runGroup(String id, {required bool close});

  /// "started", "focused" or "notFocused".
  Future<String> start(String id);

  /// "closed", "stillOpen", "elevated" or "notRunning".
  Future<String> closeApp(String id, {required bool force});
  Future<void> setPinned(String id, bool pinned);

  /// "lock", "restart" or "shutdown".
  Future<void> power(String action);

  Future<Panel> panel(String id);

  /// Returns the result ("started", "focused", "notFocused" or "done") and what the plugin wants to say.
  Future<(String, String?)> act(String id, String actionId);

  /// Opens the Control connection. Throws [PcError] ("controlOff", "paused", "notSignedIn"...) with words for the person.
  Future<ControlChannel> openControl();
  void close();
}

/// HTTPS to one address of the PC. Only the certificate seen at pairing is accepted.
class PinnedClient implements PcApi {
  PinnedClient({required this.host, required this.port, required String pin, this.token}) {
    // No trusted roots, so every certificate goes through the callback, even a publicly signed one.
    _http = HttpClient(context: SecurityContext(withTrustedRoots: false))
      ..connectionTimeout = const Duration(seconds: 3)
      ..maxConnectionsPerHost = 4
      ..badCertificateCallback = (cert, _, _) => sha256.convert(cert.der).toString().toUpperCase() == pin.toUpperCase();
  }

  final String host;
  final int port;
  final String? token;
  late final HttpClient _http;

  Future<Uint8List> _send(String method, String path,
      {Object? body, Map<String, String>? query, Duration timeout = const Duration(seconds: 40), void Function(HttpHeaders)? headers}) async {
    Future<Uint8List> run() async {
      final request = await _http.openUrl(method, Uri(scheme: 'https', host: host, port: port, path: path, queryParameters: query));
      if (token != null) request.headers.set(HttpHeaders.authorizationHeader, 'Bearer $token');
      if (body != null) {
        final bytes = utf8.encode(jsonEncode(body));
        request.headers.contentType = ContentType.json;
        request.contentLength = bytes.length;
        request.add(bytes);
      }
      final response = await request.close();
      headers?.call(response.headers);
      final data = await response.fold(BytesBuilder(copy: false), (b, chunk) => b..add(chunk));
      if (response.statusCode >= 400) {
        var code = 'error', message = 'The PC answered with an error (${response.statusCode}).';
        try {
          final j = jsonDecode(utf8.decode(data.toBytes())) as Map<String, dynamic>;
          code = j['error'] as String;
          message = j['message'] as String;
        } on Object {
          // Not the PC's error shape; keep the general message.
        }
        throw PcError(response.statusCode, code, message);
      }
      return data.takeBytes();
    }

    return run().timeout(timeout);
  }

  Future<dynamic> _json(String method, String path, {Object? body, Map<String, String>? query, Duration timeout = const Duration(seconds: 40)}) async =>
      jsonDecode(utf8.decode(await _send(method, path, body: body, query: query, timeout: timeout)));

  @override
  Future<String> session() async => (await _json('GET', '/api/v1/status', timeout: const Duration(seconds: 4)))['session'] as String;

  @override
  Future<List<PcApp>> apps() async =>
      ((await _json('GET', '/api/v1/apps')) as List).map((e) => PcApp.fromJson(e as Map<String, dynamic>)).toList();

  @override
  Future<Uint8List> icon(String id) => _send('GET', '/api/v1/apps/$id/icon');

  @override
  Future<String> start(String id) async => (await _json('POST', '/api/v1/apps/$id/start'))['result'] as String;

  @override
  Future<String> closeApp(String id, {required bool force}) async =>
      (await _json('POST', '/api/v1/apps/$id/close', body: {'force': force}))['result'] as String;

  @override
  Future<void> setPinned(String id, bool pinned) async => _send('PUT', '/api/v1/apps/$id/pin', body: {'pinned': pinned});

  @override
  Future<void> power(String action) async => _send('POST', '/api/v1/power', body: {'action': action}, timeout: const Duration(seconds: 10));

  @override
  Future<Panel> panel(String id) async =>
      Panel.fromJson((await _json('GET', '/api/v1/apps/$id/panel', query: {'ui': '$panelVersion'})) as Map<String, dynamic>);

  @override
  Future<(String, String?)> act(String id, String actionId) async {
    // Switching can mean closing an app first, so allow longer than usual.
    final j = await _json('POST', '/api/v1/apps/$id/panel/actions/${Uri.encodeComponent(actionId)}', timeout: const Duration(seconds: 90));
    return (j['result'] as String, j['message'] as String?);
  }

  @override
  Future<(Set<String>, String?)> running() async {
    String? revision;
    final data = await _send('GET', '/api/v1/running', timeout: const Duration(seconds: 6), headers: (h) => revision = h.value('x-revision'));
    return ((jsonDecode(utf8.decode(data)) as List).cast<String>().toSet(), revision);
  }

  @override
  Future<(Set<String>, Set<String>, String?)> activity() async {
    try {
      String? revision;
      final data = await _send('GET', '/api/v1/activity', timeout: const Duration(seconds: 6), headers: (h) => revision = h.value('x-revision'));
      final j = jsonDecode(utf8.decode(data)) as Map<String, dynamic>;
      return (((j['running'] as List?) ?? const []).cast<String>().toSet(), ((j['background'] as List?) ?? const []).cast<String>().toSet(), revision);
    } on PcError catch (e) {
      if (e.status != 404) rethrow;
      final (open, revision) = await running();   // an older PC
      return (open, <String>{}, revision);
    }
  }

  @override
  Future<List<PcGroup>> groups() async =>
      ((await _json('GET', '/api/v1/groups')) as List).map((e) => PcGroup.fromJson(e as Map<String, dynamic>)).toList();

  @override
  Future<List<Shortcut>> shortcuts() async => parseShortcuts(await _json('GET', '/api/v1/shortcuts'));

  @override
  Future<ControlLayout> layout() async => ControlLayout.parse(await _json('GET', '/api/v1/layout'));

  @override
  Future<List<GroupResult>> runGroup(String id, {required bool close}) async {
    // Waits between apps and plugin switches add up.
    final j = await _json('POST', '/api/v1/groups/$id/${close ? 'close' : 'start'}', timeout: const Duration(minutes: 5));
    return (j as List).map((e) => GroupResult.fromJson(e as Map<String, dynamic>)).toList();
  }

  @override
  Future<ControlChannel> openControl() async {
    try {
      // The same pinned client, so the same certificate is the only one accepted.
      final socket = await WebSocket.connect('wss://$host:$port/api/v1/control',
              headers: {HttpHeaders.authorizationHeader: 'Bearer $token'}, customClient: _http)
          .timeout(const Duration(seconds: 6));
      return await SocketControlChannel.start(socket);
    } on PcError {
      rethrow;
    } on Object {
      // The upgrade was refused or never came. Ask the same address plainly: the PC says why (off, paused, signed out).
      try {
        await _send('GET', '/api/v1/control', timeout: const Duration(seconds: 5));
      } on PcError catch (e) {
        if (e.code != 'notSocket') rethrow;
      } on Object {
        // Could not reach it at all.
      }
      throw PcError(0, 'unreachable', 'Could not open the Control connection to the PC.');
    }
  }

  @override
  void close() => _http.close(force: true);

  /// Tries each address in the code until one answers.
  static Future<PairedPc> pair(PairingCode code, String deviceName) async {
    for (final host in code.hosts) {
      final client = PinnedClient(host: host, port: code.port, pin: code.pin);
      try {
        final j = await client._json('POST', '/api/v1/pair',
            body: {'secret': code.secret, 'deviceName': deviceName}, timeout: const Duration(seconds: 5));
        return PairedPc(
            id: code.id, name: code.name, hosts: code.hosts, port: code.port, pin: code.pin, mac: code.mac, token: j['token'] as String)
            .preferring(host);
      } on IOException {
        continue; // wrong network adapter; try the next address
      } on TimeoutException {
        continue;
      } finally {
        client.close();
      }
    }
    throw PcError(0, 'unreachable', 'Could not reach the PC. Check that the phone is on the same network and that Windows Firewall allows Quick Starts.');
  }
}
