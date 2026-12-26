/// Which apps the drawer shows and in what order. Plain Dart, so it can be tested without a screen.
library;

import '../pc/client.dart';

enum AppSort { az, recent }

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
      'open' => a.running,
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

/// The apps to list. [recent] maps an app id to when it was last started from the phone (milliseconds).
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
  list.sort(sort == AppSort.az
      ? byName
      : (x, y) {
          final c = (recent[y.id] ?? 0).compareTo(recent[x.id] ?? 0);
          return c != 0 ? c : byName(x, y);
        });
  return list;
}

/// Text on the sort and filter button, e.g. "A-Z" or "Recent, Desktop".
String viewLabel(AppSort sort, String type) =>
    '${sort == AppSort.az ? 'A–Z' : 'Recent'}${type == 'any' ? '' : ' · ${appTypes[type]!.split(' ').first}'}';
