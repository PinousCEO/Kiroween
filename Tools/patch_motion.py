G = 'BlackGate/Assets/BlackGate/'


def patch(p, pairs):
    s = open(p, encoding='utf-8').read()
    for a, b in pairs:
        assert a in s, (p, a[:90])
        s = s.replace(a, b)
    open(p, 'w', encoding='utf-8').write(s)


patch(G + 'BlackGateGame.cs', [
    ('            rehearsal = Arg("-gate-rehearsal");', '            motionRun = Arg("-gate-motion");\n            rehearsal = Arg("-gate-rehearsal") || motionRun;'),
    ('            if (rehearsal) StartCoroutine(Rehearse());', '            if (motionRun) StartCoroutine(Motion()); else if (rehearsal) StartCoroutine(Rehearse());'),
    ('            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.1f);', '            float dt = motionStep > 0 ? motionStep : Mathf.Min(Time.unscaledDeltaTime, 0.1f);'),
])
patch(G + 'Game/Rehearsal.cs', [
    ('"../../../QA/Play"));', '"../../../QA/" + evidenceFolder));'),
])
print('motion ok')
