import 'dart:io';
import 'dart:typed_data';

import 'package:quick_starts/pc/client.dart';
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

/// How the fake PC behaves; change it between calls.
class FakePc {
  String sessionState = 'active';
  bool reachable = true;
  bool removed = false;
  bool paused = false;
  String? onlyHost;
  int checks = 0;

  /// Ids of open and pinned apps, what was asked of the PC, and what a polite close returns.
  final Set<String> running = {};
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
          PcApp(id: 'a$i', name: sampleApps[i], kind: sampleKinds[sampleApps[i]] ?? 'desktop', category: sampleCategories[sampleApps[i]] ?? 'other', iconHash: '', pinned: pc.pinned.contains('a$i'), running: pc.running.contains('a$i'), hasPanel: pc.withPanel.contains('a$i'))
      ];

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
