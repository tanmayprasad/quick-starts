/// The phone's side of the Control connection (docs/protocol.md, "Control"). Plain Dart, so tool scripts can use it.
library;

import 'dart:async';
import 'dart:convert';
import 'dart:io';

/// What the touchpad does to the PC.
abstract class PadSink {
  void move(int dx, int dy);

  /// [button] is "l", "r" or "m".
  void button(String button, bool down);
  void scroll(int x, int y);
}

/// Presses and releases single keys on the PC.
abstract class KeySink {
  void key(String name, bool down);
}

/// One open connection to the PC's mouse and keyboard.
abstract class ControlChannel implements PadSink, KeySink {
  @override
  void key(String name, bool down);
  void text(String text);

  /// Presses the keys in order and releases them in reverse.
  void shortcut(List<String> keys);

  /// Completes when the connection ends, whoever ended it.
  Future<void> get done;
  void close();
}

/// The connection over a WebSocket. Moves and scrolls are added together and sent about sixty times a second at most.
class SocketControlChannel implements ControlChannel {
  SocketControlChannel._(this._socket) {
    _ping = Timer.periodic(const Duration(seconds: 15), (_) => _send({'t': 'ping'}));
  }

  final WebSocket _socket;
  final _done = Completer<void>();
  final _ready = Completer<void>();
  late final Timer _ping;
  Timer? _flushTimer;
  int _mx = 0, _my = 0, _sx = 0, _sy = 0;

  static const _flushEvery = Duration(milliseconds: 16);
  static const _maxMove = 300, _maxScroll = 1200;

  /// Says hello and waits for the PC's "ready". Throws if it does not come.
  static Future<SocketControlChannel> start(WebSocket socket) async {
    final channel = SocketControlChannel._(socket);
    socket.listen(
      (data) {
        if (data is String && data.contains('"ready"') && !channel._ready.isCompleted) channel._ready.complete();
      },
      onDone: channel._finish,
      onError: (Object _) => channel._finish(),
      cancelOnError: true,
    );
    channel._send({'t': 'hello', 'v': 1});
    try {
      await Future.any([channel._ready.future, channel._done.future.then((_) => throw const SocketException('closed'))])
          .timeout(const Duration(seconds: 5));
    } on Object {
      channel.close();
      rethrow;
    }
    return channel;
  }

  @override
  Future<void> get done => _done.future;

  void _finish() {
    _ping.cancel();
    _flushTimer?.cancel();
    if (!_done.isCompleted) _done.complete();
  }

  void _send(Map<String, Object?> message) {
    if (_done.isCompleted) return;
    try {
      _socket.add(jsonEncode(message));
    } on Object {
      _finish();
    }
  }

  void _schedule() => _flushTimer ??= Timer(_flushEvery, _flush);

  void _flush() {
    _flushTimer?.cancel();
    _flushTimer = null;
    if (_mx != 0 || _my != 0) {
      final x = _mx.clamp(-_maxMove, _maxMove), y = _my.clamp(-_maxMove, _maxMove);
      _mx -= x;
      _my -= y;
      _send({'t': 'm', 'x': x, 'y': y});
    }
    if (_sx != 0 || _sy != 0) {
      final x = _sx.clamp(-_maxScroll, _maxScroll), y = _sy.clamp(-_maxScroll, _maxScroll);
      _sx -= x;
      _sy -= y;
      _send({'t': 's', 'x': x, 'y': y});
    }
    if (_mx != 0 || _my != 0 || _sx != 0 || _sy != 0) _schedule();
  }

  @override
  void move(int dx, int dy) {
    _mx += dx;
    _my += dy;
    _schedule();
  }

  @override
  void scroll(int x, int y) {
    _sx += x;
    _sy += y;
    _schedule();
  }

  // Everything else goes straight out, after any movement waiting to be sent, so the order is the order of the touches.
  @override
  void button(String button, bool down) {
    _flush();
    _send({'t': 'b', 'b': button, 'd': down});
  }

  @override
  void key(String name, bool down) {
    _flush();
    _send({'t': 'k', 'k': name, 'd': down});
  }

  @override
  void text(String text) {
    _flush();
    // The PC takes at most 100 characters at a time.
    final runes = text.runes.toList();
    for (var i = 0; i < runes.length; i += 100) {
      _send({'t': 'x', 's': String.fromCharCodes(runes.skip(i).take(100))});
    }
  }

  @override
  void shortcut(List<String> keys) {
    _flush();
    _send({'t': 'c', 'k': keys});
  }

  @override
  void close() {
    _flushTimer?.cancel();
    _ping.cancel();
    _socket.close().catchError((Object _) {});
    _finish();
  }
}
