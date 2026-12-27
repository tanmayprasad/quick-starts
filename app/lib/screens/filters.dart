/// Which apps the drawer shows and in what order. Plain Dart, so it can be tested without a screen.
library;

import '../pc/client.dart';

/// How the drawer is ordered: by name, by when the app was last used, or by when it was added (newest first).
enum AppSort { az, recent, added }

/// The "Show" choices: the way the PC knows an app.
const appTypes = {'any': 'All types', 'desktop': 'Desktop apps', 'store': 'Store apps', 'custom': 'Added on the PC'};

/// Category ids in the order their chips appear. "other" has no chip: those apps are in All.
const categoryNames = {
  'games': 'Games',
  'browsers': 'Browsers',
  'media': 'Media',
  'chat': 'Chat',
  'dev': 'Dev',
  'office': 'Office',
  'tools': 'Tools',
};

class FilterChipInfo {
  const FilterChipInfo(this.id, this.label, this.count);
  final String id, label;
  final int count;
}

bool _matches(PcApp a, String filter) => switch (filter) {
      'all' => true,
      'open' => a.isOpen,
      'pinned' => a.pinned,
      _ => a.category == filter,
    };

List<PcApp> _ofType(List<PcApp> apps, String type) => type == 'any' ? apps : apps.where((a) => a.kind == type).toList();

/// The chips to show: All and Open always; Pinned and each category only while something is in them.
/// Counts follow the chosen type, so a chip never promises apps that the type then hides.
List<FilterChipInfo> chipsFor(List<PcApp> apps, String type) {
  final pool = _ofType(apps, type);
  int count(String f) => pool.where((a) => _matches(a, f)).length;
  return [
    FilterChipInfo('all', 'All', pool.length),
    FilterChipInfo('open', 'Open', count('open')),
    if (count('pinned') > 0) FilterChipInfo('pinned', 'Pinned', count('pinned')),
    for (final e in categoryNames.entries)
      if (count(e.key) > 0) FilterChipInfo(e.key, e.value, count(e.key)),
  ];
}

/// When an app was last used, in milliseconds: the later of what the PC saw (it also knows what was opened on the PC itself) and
/// what this phone started. 0 for an app never used.
int lastUsedMs(PcApp a, Map<String, int> recent) {
  final pc = a.lastUsed * 1000;
  final phone = recent[a.id] ?? 0;
  return pc > phone ? pc : phone;
}

/// The apps to list. [recent] maps an app id to when it was last started from this phone (milliseconds).
/// Apps never used sort after the used ones, and apps with no known date after the dated ones, each in A to Z order.
List<PcApp> viewOf(
  List<PcApp> apps, {
  String filter = 'all',
  String type = 'any',
  String query = '',
  AppSort sort = AppSort.az,
  Map<String, int> recent = const {},
}) {
  final q = query.trim().toLowerCase();
  final list = _ofType(apps, type).where((a) => _matches(a, filter) && (q.isEmpty || a.name.toLowerCase().contains(q))).toList();
  int byName(PcApp x, PcApp y) => x.name.toLowerCase().compareTo(y.name.toLowerCase());
  int newestFirst(int Function(PcApp) key, PcApp x, PcApp y) {
    final c = key(y).compareTo(key(x));
    return c != 0 ? c : byName(x, y);
  }

  switch (sort) {
    case AppSort.az:
      list.sort(byName);
    case AppSort.recent:
      list.sort((x, y) => newestFirst((a) => lastUsedMs(a, recent), x, y));
    case AppSort.added:
      list.sort((x, y) => newestFirst((a) => a.added, x, y));
  }
  return list;
}

/// Text on the sort and filter button, e.g. "A-Z" or "Recent, Desktop".
String viewLabel(AppSort sort, String type) =>
    '${switch (sort) { AppSort.az => 'A–Z', AppSort.recent => 'Recent', AppSort.added => 'Newest' }}${type == 'any' ? '' : ' · ${appTypes[type]!.split(' ').first}'}';
