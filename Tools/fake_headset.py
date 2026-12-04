"""python Tools/fake_headset.py [pc-address]
Stands in for the Quest on the network: sends the same 'gate.pose' reports the headset sends and waits for the PC
game to answer with 'gate.state'. Tries each discovery route the headset uses, one after another.
Run the PC game first. Run this from ANOTHER machine on the same network to test the firewall as well."""
import json, socket, sys, time, uuid

PORT = 47631


def local_addresses():
    out = []
    try:
        for info in socket.getaddrinfo(socket.gethostname(), None, socket.AF_INET):
            a = info[4][0]
            if not a.startswith('127.') and a not in out:
                out.append(a)
    except OSError:
        pass
    return out


def pose(seq, session, t):
    v = lambda x, y, z: {'x': x, 'y': y, 'z': z}
    head = {'eye': v(0.05, 0.08, -0.62), 'forward': v(0, 0, 1), 'hand': v(0.24, -0.14, -0.5), 'handForward': v(0, 0, 1), 'handValid': True,
            'desk': v(0.2, -0.245, -0.25), 'seat': v(0, 0.07, -0.66), 'behind': v(0.45, -0.985, -2.05), 'watch': v(-1.25, -0.985, -0.55),
            'ceiling': v(0.05, 1.42, -0.75), 'landing': v(0.62, -0.985, -1.25), 'size': {'x': 0.598, 'y': 0.336}, 'tracked': True, 'sent': t}
    env = {'v': 1, 'type': 'gate.pose', 'id': session, 'seq': seq, 't': t, 'body': {'json': json.dumps(head)}}
    return json.dumps(env).encode('utf-8')


def try_route(label, address, seconds=2.5):
    sock = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    sock.setsockopt(socket.SOL_SOCKET, socket.SO_BROADCAST, 1)
    sock.bind(('', 0))
    sock.settimeout(0.1)
    session = uuid.uuid4().hex
    start = time.time(); seq = 0; replies = 0; first = None; sender = None; state = None
    while time.time() - start < seconds:
        seq += 1
        try:
            sock.sendto(pose(seq, session, time.time() - start), (address, PORT))
        except OSError as e:
            print('  %-22s %-16s SEND FAILED: %s' % (label, address, e)); sock.close(); return False
        try:
            data, who = sock.recvfrom(16384)
            env = json.loads(data.decode('utf-8'))
            if env.get('type') == 'gate.state':
                replies += 1
                if first is None:
                    first = time.time() - start; sender = who[0]; state = json.loads(env['body']['json'])
        except (socket.timeout, ConnectionResetError):
            pass
    sock.close()
    if replies:
        print('  %-22s %-16s OK    first answer after %.2f s from %s, %d snapshots, page/cell in snapshot: cell=%s view=%s' % (
            label, address, first, sender, replies, state.get('cell'), state.get('view')))
    else:
        print('  %-22s %-16s NO ANSWER' % (label, address))
    return replies > 0


if __name__ == '__main__':
    routes = []
    if len(sys.argv) > 1:
        routes.append(('given address', sys.argv[1]))
    else:
        routes.append(('limited broadcast', '255.255.255.255'))
        for a in local_addresses():
            parts = a.split('.')
            routes.append(('directed broadcast /24', '.'.join(parts[:3] + ['255'])))
            routes.append(('this machine', a))
    print('fake headset -> UDP %d' % PORT)
    ok = 0
    for label, address in routes:
        ok += try_route(label, address)
        time.sleep(1.0)            # the PC holds a link for 0.75 s before it accepts another headset
    print('%d of %d routes answered' % (ok, len(routes)))
    sys.exit(0 if ok else 1)
