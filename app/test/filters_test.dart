import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/pc/client.dart';
import 'package:quick_starts/screens/filters.dart';

PcApp app(String id, String name,
        {String kind = 'desktop', String category = 'other', bool pinned = false, bool running = false, bool background = false, int added = 0, int lastUsed = 0}) =>
    PcApp(id: id, name: name, kind: kind, iconHash: '', category: category, pinned: pinned, running: running, background: background, added: added, lastUsed: lastUsed);

void main() {
  final apps = [
    app('1', 'Zed', category: 'dev', running: true),
    app('2', 'alpha', category: 'games', pinned: true),
    app('3', 'Beta', kind: 'store', category: 'games'),
    app('4', 'Gamma', kind: 'custom'),
  ];

  test('A to Z ignores letter case', () {
    expect(viewOf(apps).map((a) => a.name), ['alpha', 'Beta', 'Gamma', 'Zed']);
  });

  test('recently used puts the newest first and falls back to A to Z', () {
    final list = viewOf(apps, sort: AppSort.recent, recent: {'4': 30, '3': 10});
    expect(list.map((a) => a.id), ['4', '3', '2', '1']);
  });

  test('filters by status and category', () {
    expect(viewOf(apps, filter: 'open').map((a) => a.id), ['1']);
    expect(viewOf(apps, filter: 'pinned').map((a) => a.id), ['2']);
    expect(viewOf(apps, filter: 'games').map((a) => a.id), ['2', '3']);
  });

  test('type and search narrow the same list', () {
    expect(viewOf(apps, type: 'store').map((a) => a.id), ['3']);
    expect(viewOf(apps, filter: 'games', type: 'desktop').map((a) => a.id), ['2']);
    expect(viewOf(apps, query: '  GAM ').map((a) => a.id), ['4']);
  });

  test('chips count what the type leaves and hide empty ones', () {
    final all = chipsFor(apps, 'any');
    expect(all.map((c) => c.id), ['all', 'open', 'pinned', 'games', 'dev']);
    expect(all.firstWhere((c) => c.id == 'games').count, 2);

    final desktop = chipsFor(apps, 'desktop');
    expect(desktop.firstWhere((c) => c.id == 'games').count, 1);
    expect(desktop.map((c) => c.id), isNot(contains('office')));
    expect(chipsFor([app('9', 'Nothing')], 'any').map((c) => c.id), ['all', 'open'], reason: 'Open is always there');
  });

  test('the button says what is in force', () {
    expect(viewLabel(AppSort.az, 'any'), 'A–Z');
    expect(viewLabel(AppSort.recent, 'store'), 'Recent · Store');
  });

  group('tray apps, last used and added', () {
    final list = [
      app('1', 'Zed', running: true),
      app('2', 'alpha', background: true, lastUsed: 100),
      app('3', 'Beta', lastUsed: 300, added: 50),
      app('4', 'Gamma', added: 400),
      app('5', 'Delta'),
    ];

    test('Open lists apps with a window and apps running in the tray, and the chip counts both', () {
      expect(viewOf(list, filter: 'open').map((a) => a.id), ['2', '1']);
      expect(chipsFor(list, 'any').firstWhere((c) => c.id == 'open').count, 2);
      expect(list[1].isOpen, isTrue);
      expect(list[2].isOpen, isFalse);
    });

    test('recently used knows what the PC saw, never-used apps come last in A to Z', () {
      expect(viewOf(list, sort: AppSort.recent).map((a) => a.id), ['3', '2', '5', '4', '1']);
    });

    test('the later of the PC and the phone wins, and a phone tap can put an app first', () {
      final byPhone = viewOf(list, sort: AppSort.recent, recent: {'5': 999 * 1000});
      expect(byPhone.first.id, '5');
      final stale = viewOf(list, sort: AppSort.recent, recent: {'2': 1000});   // the PC saw it later (300 s is 300000 ms)
      expect(stale.map((a) => a.id).take(2), ['3', '2']);
    });

    test('recently added puts the newest first, apps without a date last', () {
      expect(viewOf(list, sort: AppSort.added).map((a) => a.id), ['4', '3', '2', '5', '1']);
    });

    test('sorts keep the filter and the search', () {
      expect(viewOf(list, filter: 'open', sort: AppSort.recent).map((a) => a.id), ['2', '1']);
      expect(viewOf(list, query: 'a', sort: AppSort.added).map((a) => a.id), ['4', '3', '2', '5']);
    });

    test('the button says which order is in force', () {
      expect(viewLabel(AppSort.added, 'any'), 'Newest');
      expect(viewLabel(AppSort.recent, 'store'), 'Recent · Store');
    });

    test('an app from an older PC has no dates and no tray flag', () {
      final a = PcApp.fromJson({'id': 'x', 'name': 'X', 'kind': 'desktop', 'iconHash': ''});
      expect([a.added, a.lastUsed, a.background, a.isOpen], [0, 0, false, false]);
      final b = PcApp.fromJson({'id': 'x', 'name': 'X', 'kind': 'desktop', 'iconHash': '', 'added': 5, 'lastUsed': 6, 'background': true});
      expect([b.added, b.lastUsed, b.background, b.isOpen], [5, 6, true, true]);
    });
  });
}
