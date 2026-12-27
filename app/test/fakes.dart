import 'dart:async';
import 'dart:io';
import 'dart:typed_data';

import 'package:quick_starts/pc/client.dart';
import 'package:quick_starts/pc/control_channel.dart';
import 'package:quick_starts/pc/layout.dart';
import 'package:quick_starts/pc/shortcuts.dart';
import 'package:quick_starts/state.dart';

// Invented names.
const sampleApps = [
  'Atlas Browser', 'Beacon Mail', 'Canvas Paint', 'Code Desk', 'Drift Music', 'Ember Games', 'Folder Hub', 'Gale Chat',
  'Harbor Notes', 'Ink Writer', 'Jade Sheets', 'Kite Video', 'Lumen Photos', 'Mosaic Calc', 'Nimbus Cloud', 'Orbit Maps',
  'Prism Editor', 'Quill Reader', 'River Radio', 'Summit Tasks', 'Tide Weather', 'Umber Books', 'Vale Camera', 'Wren Timer',
];

/// What the fake PC says about a few apps; every other one is a desktop app of no category.
const sampleCategories = {'Ember Games': 'games', 'Atlas Browser': 'browsers', 'Gale Chat': 'chat', 'Drift Music': 'media', 'Kite Video': 'media'};
const sampleKinds = {'Mosaic Calc': 'store', 'Wren Timer': 'custom', 'Lumen Photos': 'store'};

class MemoryStorage implements PcStorage {
  String? value;
  @override
  Future<String?> read() async => value;
  @override
  Future<void> write(String? v) async => value = v;
  String? prefs;
  @override
  Future<String?> readPrefs() async => prefs;
  @override
  Future<void> writePrefs(String v) async => prefs = v;
}

/// A Control connection that only writes down what it was asked.
class FakeChannel implements ControlChannel {
  final log = <String>[];
  final _done = Completer<void>();
  @override
  void move(int dx, int dy) => log.add('move $dx,$dy');
  @override
  void button(String button, bool down) => log.add('$button ${down ? 'down' : 'up'}');
  @override
  void scroll(int x, int y) => log.add('scroll $x,$y');
  @override
  void key(String name, bool down) => log.add('key $name ${down ? 'down' : 'up'}');
  @override
  void text(String text) => log.add('text $text');
  @override
  void shortcut(List<String> keys) => log.add('shortcut ${keys.join('+')}');
  @override
  Future<void> get done => _done.future;
  @override
  void close() {
    log.add('closed');
    if (!_done.isCompleted) _done.complete();
  }

  /// The PC ended the connection.
  void drop() {
    if (!_done.isCompleted) _done.complete();
  }
}

/// How the fake PC behaves; change it between calls.
class FakePc {
  /// The Control grid the PC sends; null is an older PC that has none.
  /// The original screen plus Lock and Settings, which the tests tap.
  ControlLayout? layout = const ControlLayout([
    LayoutPanel('pad', 0, 0, 3, 5),
    LayoutPanel('scroll', 3, 0, 1, 5),
    LayoutPanel('windows', 0, 5, 4, 1),
    LayoutPanel('left', 0, 6, 2, 1),
    LayoutPanel('right', 2, 6, 2, 1),
    LayoutPanel('keys', 0, 7, 2, 1),
    LayoutPanel('keyboard', 2, 7, 2, 1),
    LayoutPanel('lock', 0, 8, 1, 1),
    LayoutPanel('settings', 1, 8, 1, 1),
  ]);

  /// The shortcuts the PC sends; null is an older PC that has none to send.
  List<Shortcut>? shortcuts = const [
    Shortcut('Ctrl', ['Ctrl']),
    Shortcut('Esc', ['Esc']),
    Shortcut('Tab', ['Tab']),
    Shortcut('Paste', ['Ctrl', 'V']),
    Shortcut('Task view', ['Win', 'Tab']),
  ];

  /// Set to refuse Control the way the PC does, and the channels opened so far.
  PcError? controlError;
  final channels = <FakeChannel>[];

  String sessionState = 'active';
  bool reachable = true;
  bool removed = false;
  bool paused = false;
  String? onlyHost;
  int checks = 0;

  /// Ids of open and pinned apps, what was asked of the PC, and what a polite close returns.
  final Set<String> running = {};

  /// Apps running with no window (the tray), and the dates the PC reports (Unix seconds).
  final Set<String> background = {};
  final Map<String, int> added = {}, lastUsed = {};
  final Set<String> pinned = {};
  final List<String> calls = [];
  String revision = 'r1';
  final List<PcGroup> groups = [];
  List<GroupResult>? groupResults;
  String closeResult = 'closed';

  /// Ids of apps with a plugin, and the panel it offers.
  final Set<String> withPanel = {};
  Panel panel = const Panel(title: 'Choose an account', items: [
    PanelItem(type: 'choice', id: '1', label: 'First', current: true),
    PanelItem(type: 'choice', id: '2', label: 'Second', confirm: 'It will restart.'),
  ]);
}

class FakeApi implements PcApi {
  FakeApi(this.pc, this.host);
  final FakePc pc;
  final String host;

  @override
  Future<String> session() async {
    if (!pc.reachable || (pc.onlyHost != null && pc.onlyHost != host)) throw const SocketException('unreachable');
    if (pc.removed) throw PcError(401, 'notPaired', 'not paired');
    if (pc.paused) throw PcError(423, 'paused', 'paused');
    return pc.sessionState;
  }

  @override
  Future<List<PcApp>> apps() async => [
        for (var i = 0; i < sampleApps.length; i++)
          PcApp(id: 'a$i', name: sampleApps[i], kind: sampleKinds[sampleApps[i]] ?? 'desktop', category: sampleCategories[sampleApps[i]] ?? 'other', iconHash: '', pinned: pc.pinned.contains('a$i'), running: pc.running.contains('a$i'), background: pc.background.contains('a$i'), added: pc.added['a$i'] ?? 0, lastUsed: pc.lastUsed['a$i'] ?? 0, hasPanel: pc.withPanel.contains('a$i'))
      ];

  @override
  Future<List<Shortcut>> shortcuts() async {
    if (pc.shortcuts == null) throw PcError(404, 'notFound', 'Not found.');
    return pc.shortcuts!;
  }

  @override
  Future<ControlLayout> layout() async {
    if (pc.layout == null) throw PcError(404, 'notFound', 'Not found.');
    return pc.layout!;
  }

  @override
  Future<ControlChannel> openControl() async {
    if (pc.controlError != null) throw pc.controlError!;
    final channel = FakeChannel();
    pc.channels.add(channel);
    return channel;
  }

  @override
  Future<String> start(String id) async {
    pc.calls.add('start $id');
    final open = !pc.running.add(id);
    return open ? 'focused' : 'started';
  }

  @override
  Future<String> closeApp(String id, {required bool force}) async {
    pc.calls.add('close $id force=$force');
    final result = force ? 'closed' : pc.closeResult;
    if (result == 'closed') pc.running.remove(id);
    return result;
  }

  @override
  Future<void> setPinned(String id, bool pinned) async => pinned ? pc.pinned.add(id) : pc.pinned.remove(id);

  @override
  Future<Uint8List> icon(String id) async => throw PcError(404, 'noIcon', 'none');

  @override
  Future<void> power(String action) async => pc.calls.add('power $action');

  @override
  Future<Panel> panel(String id) async => pc.panel;

  @override
  Future<(String, String?)> act(String id, String actionId) async {
    pc.calls.add('act $id $actionId');
    return ('started', null);
  }

  @override
  Future<(Set<String>, Set<String>, String?)> activity() async {
    if (!pc.reachable) throw const SocketException('unreachable');
    pc.checks++;
    return ({...pc.running}, {...pc.background}, pc.revision);
  }

  @override
  Future<(Set<String>, String?)> running() async {
    if (!pc.reachable) throw const SocketException('unreachable');
    pc.checks++;
    return ({...pc.running}, pc.revision);
  }

  @override
  Future<List<PcGroup>> groups() async => [...pc.groups];

  @override
  Future<List<GroupResult>> runGroup(String id, {required bool close}) async {
    pc.calls.add('group $id close=$close');
    final ids = pc.groups.firstWhere((g) => g.id == id).appIds;
    close ? pc.running.removeAll(ids) : pc.running.addAll(ids);
    return pc.groupResults ?? [for (final i in ids) GroupResult(name: i, result: close ? 'closed' : 'started')];
  }

  @override
  void close() {}
}

final samplePc = PairedPc(
    id: 'pc1', name: 'Sample PC', hosts: ['10.0.0.2'], port: 8770, pin: 'AA', token: 't', mac: ['00:11:22:33:44:55']);

Future<AppState> pairedState([FakePc? pc, MemoryStorage? storage, List<String> discovered = const []]) async {
  final fake = pc ?? FakePc();
  final state = AppState(
      storage: storage ?? MemoryStorage(), connector: (_, host) => FakeApi(fake, host), discover: (_) async => discovered, settle: Duration.zero);
  await state.adopt(samplePc);
  return state;
}
