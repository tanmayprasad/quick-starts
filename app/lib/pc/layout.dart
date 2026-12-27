/// How the Control screen is laid out. The user arranges it on the PC (the manager's Control page); the phone draws what it
/// is sent. Plain Dart. The rules match the PC's (docs/protocol.md, "Layout"): a grid of the size the PC sends (6 columns by 16
/// rows now; an older PC sends 4 by 9), panels that never overlap.
library;

/// The first grid, which an older PC (no `rows`, or 4 columns) still sends.
const layoutColumns = 4;
const layoutRows = 9;

/// Every panel the phone can draw.
const panelIds = <String>['pad', 'scroll', 'windows', 'left', 'right', 'keys', 'keyboard', 'lock', 'settings'];

class LayoutPanel {
  const LayoutPanel(this.id, this.x, this.y, this.w, this.h);
  final String id;
  final int x, y, w, h;

  bool overlaps(LayoutPanel o) => x < o.x + o.w && o.x < x + w && y < o.y + o.h && o.y < y + h;

  bool isValid({int columns = layoutColumns, int rows = layoutRows}) =>
      panelIds.contains(id) && w >= (id == 'pad' ? 2 : 1) && h >= (id == 'pad' ? 2 : 1) && x >= 0 && y >= 0 && x + w <= columns && y + h <= rows;

  @override
  bool operator ==(Object other) => other is LayoutPanel && other.id == id && other.x == x && other.y == y && other.w == w && other.h == h;

  @override
  int get hashCode => Object.hash(id, x, y, w, h);
}

class ControlLayout {
  const ControlLayout(this.panels, {this.columns = layoutColumns, this.gridRows = layoutRows});
  final List<LayoutPanel> panels;

  /// The size of the grid the panels sit on.
  final int columns, gridRows;

  /// The Control screen as it was before the grid, and what an older PC (which sends no layout) gets.
  static const original = ControlLayout([
    LayoutPanel('pad', 0, 0, 3, 5),
    LayoutPanel('scroll', 3, 0, 1, 5),
    LayoutPanel('windows', 0, 5, 4, 1),
    LayoutPanel('left', 0, 6, 2, 1),
    LayoutPanel('right', 2, 6, 2, 1),
    LayoutPanel('keys', 0, 7, 2, 1),
    LayoutPanel('keyboard', 2, 7, 2, 1),
  ]);

  LayoutPanel? of(String id) {
    for (final p in panels) {
      if (p.id == id) return p;
    }
    return null;
  }

  bool has(String id) => of(id) != null;

  /// The rows the grid uses (the PC sends no empty rows between panels, but a gap is closed here anyway).
  int get rows => panels.fold(0, (m, p) => p.y + p.h > m ? p.y + p.h : m);

  /// Rows in the order they are drawn. While the phone keyboard is up, the rows holding the key bar and the keyboard button
  /// move to the bottom, so they sit just above the keys whatever the user's arrangement.
  List<int> rowOrder({required bool keyboardUp}) {
    final all = [for (var r = 0; r < rows; r++) r];
    if (!keyboardUp) return all;
    bool pulled(int r) => panels.any((p) => (p.id == 'keys' || p.id == 'keyboard') && r >= p.y && r < p.y + p.h);
    return [...all.where((r) => !pulled(r)), ...all.where(pulled)];
  }

  /// Whether a row holds the touchpad or any other panel that is more than one row tall, so it takes the space that is left.
  bool rowGrows(int r) => panels.any((p) => p.id == 'pad' && r >= p.y && r < p.y + p.h);

  /// Anything damaged or impossible gives the original screen, so the phone always has a touchpad to draw.
  static ControlLayout parse(Object? json) {
    if (json is! Map<String, dynamic>) return original;
    final raw = json['panels'];
    if (raw is! List) return original;
    final c = json['columns'];
    final columns = c is int && c >= 1 && c <= 12 ? c : layoutColumns;
    final r = json['rows'];
    final gridRows = r is int && r >= 1 && r <= 40 ? r : (columns == layoutColumns ? layoutRows : 16);
    final panels = <LayoutPanel>[];
    for (final item in raw) {
      if (item is! Map<String, dynamic>) continue;
      final id = item['id'], x = item['x'], y = item['y'], w = item['w'], h = item['h'];
      if (id is! String || x is! int || y is! int || w is! int || h is! int) continue;
      final p = LayoutPanel(id, x, y, w, h);
      if (!p.isValid(columns: columns, rows: gridRows) || panels.any((q) => q.id == id || q.overlaps(p))) continue;
      panels.add(p);
    }
    return panels.any((p) => p.id == 'pad') ? ControlLayout(panels, columns: columns, gridRows: gridRows) : original;
  }
}
