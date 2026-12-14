/// Wake-on-LAN and finding the PC again by mDNS.
library;

import 'dart:io';
import 'dart:typed_data';

import 'package:nsd/nsd.dart' as nsd;

/// Six 0xFF bytes, then the adapter's address sixteen times. Null for a malformed address.
Uint8List? magicPacket(String mac) {
  final parts = mac.split(RegExp('[:-]'));
  if (parts.length != 6) return null;
  final bytes = parts.map((p) => int.tryParse(p, radix: 16)).toList();
  if (bytes.any((b) => b == null || b < 0 || b > 255)) return null;
  return Uint8List.fromList([...List.filled(6, 0xFF), for (var i = 0; i < 16; i++) ...bytes.cast<int>()]);
}

/// Broadcasts a wake packet for each adapter. The PC cannot confirm it; the caller checks whether it comes back.
Future<void> wake(List<String> macs, List<String> hosts) async {
  final socket = await RawDatagramSocket.bind(InternetAddress.anyIPv4, 0);
  try {
    socket.broadcastEnabled = true;
    // The general broadcast, plus each known subnet's (assuming the usual /24 home network).
    final targets = {'255.255.255.255', for (final h in hosts) if (InternetAddress.tryParse(h) != null) '${h.substring(0, h.lastIndexOf('.'))}.255'};
    for (var repeat = 0; repeat < 3; repeat++) {
      for (final mac in macs) {
        final packet = magicPacket(mac);
        if (packet == null) continue;
        for (final target in targets) {
          socket.send(packet, InternetAddress(target), 9);
        }
      }
      await Future<void>.delayed(const Duration(milliseconds: 100));
    }
  } finally {
    socket.close();
  }
}

/// Current addresses of the PC with this id, for when its saved address no longer answers.
Future<List<String>> discover(String id) async {
  final found = <String>{};
  final discovery = await nsd.startDiscovery('_quickstarts._tcp', autoResolve: true, ipLookupType: nsd.IpLookupType.v4);
  discovery.addServiceListener((service, status) {
    final bytes = service.txt?['id'];
    if (status != nsd.ServiceStatus.found || bytes == null || String.fromCharCodes(bytes) != id) return;
    found.addAll(service.addresses?.map((a) => a.address) ?? const []);
  });
  await Future<void>.delayed(const Duration(seconds: 3));
  await nsd.stopDiscovery(discovery);
  return found.toList();
}
