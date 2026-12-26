import 'package:flutter_test/flutter_test.dart';
import 'package:quick_starts/pc/client.dart';
import 'package:quick_starts/screens/filters.dart';

PcApp app(String id, String name, {String kind = 'desktop', String category = 'other', bool pinned = false, bool running = false}) =>
    PcApp(id: id, name: name, kind: kind, iconHash: '', category: category, pinned: pinned, running: running);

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
}
