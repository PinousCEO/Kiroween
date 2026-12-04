using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR;
using UnityEngine.XR.Hands;

namespace BlackGate
{
    /// <summary>The Quest half: measure the room once, report the head, draw what the PC says is in the room.</summary>
    public partial class BlackGateGame
    {
        QuestSurvey survey;
        float feltHuntHit=-100;
        readonly GateWire idle = new GateWire { paused = true, casual = true };

        void StartHeadset()
        {
            var cam = Camera.main;
            if (!cam) throw new InvalidOperationException("The Quest scene needs the XR Origin camera tagged MainCamera");
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0, 0, 0, 0);     // passthrough shows wherever nothing is drawn
            cam.allowHDR = false;
            cam.cullingMask &= ~((1 << Realm.ScreenLayer) | (1 << GlassComposite.Layer));
            var cameraData = cam.GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
            if (cameraData) cameraData.renderPostProcessing = false;
            stage = new StageView(gate, catalog, true, casualLaunch: true);
            try { link = new GateLink(true); } catch (Exception e) { Debug.LogWarning("BLACK GATE: LAN link unavailable: " + e.Message); }
            survey = new QuestSurvey(gate, cam, stage.kit);
            survey.sample.reportsArenaReady=true;
        }

        void UpdateHeadset(float dt)
        {
            bool connected = link != null && link.Fresh;
            if (connected && link.wire != null) survey.ShortSurvey = link.wire.rogueSurvey;
            survey.Tick(connected, link == null ? "LAN link could not be opened" : connected ? "PC " + link.PeerAddress : "asking " + link.RouteCount + " routes on UDP " + GateLink.Port);
            link?.Tick(survey.sample, null);
            gate.Clip(-1);
            var remote = link?.wire;
            if (remote == null || !survey.sample.tracked || !connected)
            {
                // no calibration or no PC: draw nothing that could be mistaken for the game continuing
                stage.Apply(idle, 0);
                if (Volume > 0) Volume = 0;
                sound?.Tick(idle, null, dt, 0, true);
                return;
            }
            // run the shared clocks forward by the measured network delay so both displays show the same instant
            float lead = remote.paused ? 0 : link.Lead;
            float time = remote.time, cue = remote.cueTime;
            remote.time += lead; if (remote.cue != (int)Cue.None) remote.cueTime += lead;
            for (int i = 0; i < Subject.Count; i++) remote.entities[i].poseTime += lead;
            remote.palm = survey.sample.palm;
            remote.palmForward = survey.sample.palmForward;
            remote.palmValid = survey.sample.palmValid;
            var focus=remote.draftFocus;
            if(!remote.paused && remote.rogue?.phase==RoguePhase.Draft)
            {
                var pose=survey.sample;
                remote.draftFocus=pose.fingerValid ? RogueDraft.Hit(pose.finger,pose.fingerForward,pose.size)
                    : pose.handValid ? RogueDraft.Hit(pose.hand,pose.handForward,pose.size) : -1;
                remote.hand=pose.fingerValid ? pose.finger : pose.hand;
                remote.handForward=pose.fingerValid ? pose.fingerForward : pose.handForward;
                remote.handValid=pose.fingerValid || pose.handValid;
            }
            stage.Apply(remote, remote.paused ? 0 : dt);
            survey.sample.readyArenaSeed=stage.RogueArenaReady && remote.rogue!=null ? remote.rogue.seed : 0;
            remote.draftFocus=focus;
            float hurt=remote.hunt?.hurtAt ?? -100;
            if(!remote.paused && hurt>=0 && hurt!=feltHuntHit && remote.cueTime-hurt<.22f)
            {
                Rumble(XRNode.RightHand); Rumble(XRNode.LeftHand);
            }
            feltHuntHit=hurt;
            if (Volume != remote.volume) Volume = remote.volume;
            sound?.Tick(remote, null, dt, remote.volume, true);
            remote.time = time; remote.cueTime = cue;
            for (int i = 0; i < Subject.Count; i++) remote.entities[i].poseTime -= lead;
        }

        static void Rumble(XRNode node)
        {
            var device=InputDevices.GetDeviceAtXRNode(node);
            if(device.TryGetHapticCapabilities(out var caps) && caps.supportsImpulse)
                device.SendHapticImpulse(0,.40f,.11f);
        }

        /// <summary>UI feedback sounds requested by the site.</summary>
        public void Sfx(Sound.Clip clip) { sound?.Play(clip, Vector3.zero, false, 0.45f); }
    }

    /// <summary>
    /// First-run measurement with the right controller: the four lit corners of the monitor, then the points in the
    /// real room where things are allowed to appear. Nothing is guessed: no automatic desk, ceiling or door.
    /// B starts over. A tracking-origin change (recentre, guardian reset) also starts over, because every stored
    /// point would otherwise be in the old frame.
    /// </summary>
    public sealed class QuestSurvey
    {
        readonly GateBoundary gate;
        readonly Camera cam;
        readonly Vector3[] corners = new Vector3[4];
        readonly List<XRInputSubsystem> origins = new List<XRInputSubsystem>();
        readonly TextMesh guide;
        readonly Transform tip, outline;
        readonly Transform[] edges = new Transform[4];
        int step;
        bool held, resetHeld;
        bool selectionHeld, triggerHeld, gripHeld, switchButtonArmed;
        readonly bool[] switchPinchArmed=new bool[2];
        struct GripSource
        {
            public bool valid, pressed, armed;
            public Vector3 palm, aim, startAim;
        }
        // Right hand, left hand, right controller. A press keeps ownership until release or loss.
        readonly GripSource[] gripSources = new GripSource[3];
        int gripOwner = -1;
        Vector3 gripVelocity;
        float gripPoseTime;

        void UpdateGrip()
        {
            int previousOwner=gripOwner;
            for (int i=0; i<gripSources.Length; i++)
            {
                ref var source=ref gripSources[i];
                if (previousOwner==i)
                {
                    if (!source.valid)
                    { sample.gripPhase=GripPhase.Lost; gripOwner=-1; }
                    else
                    {
                        float now=Time.unscaledTime, dt=now-gripPoseTime;
                        if (dt>.0001f && dt<.12f)
                        {
                            Vector3 speed=Vector3.ClampMagnitude((source.palm-sample.gripPalm)/dt,4f);
                            gripVelocity=Vector3.Lerp(gripVelocity,speed,1-Mathf.Exp(-dt*19f));
                        }
                        else gripVelocity=Vector3.zero;
                        // A gentle opening follows the pointing ray. A deliberate cast follows
                        // the moving hand; use that direction for the preview and release alike.
                        float swing=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.42f,1.20f,gripVelocity.magnitude));
                        sample.gripAim=swing>0 ? Vector3.Slerp(source.aim,gripVelocity.normalized,swing).normalized : source.aim;
                        sample.gripPalm=source.palm;
                        gripPoseTime=now;
                        if (!source.pressed)
                        { sample.gripPhase=GripPhase.Released; gripOwner=-1; }
                    }
                }
                else if (previousOwner<0 && gripOwner<0 && source.valid && source.pressed && source.armed)
                {
                    gripOwner=i;
                    sample.gripSequence++;
                    sample.gripPhase=GripPhase.Holding;
                    sample.gripStart=sample.gripPalm=source.palm;
                    sample.gripStartAim=source.startAim;
                    sample.gripAim=source.aim;
                    gripVelocity=Vector3.zero;
                    gripPoseTime=Time.unscaledTime;
                }
                source.armed=source.valid && !source.pressed;
            }
        }
        float nextSpellSwitch;
        void SwitchSpell()
        {
            if(Time.unscaledTime<nextSpellSwitch)return;
            sample.spellSwitchSerial++;
            nextSpellSwitch=Time.unscaledTime+.30f;
        }
        readonly RecallPull[] pulls = { new RecallPull(), new RecallPull() };
        int castingHand, fingerHand;
        readonly Vector3[] openFinger = new Vector3[2], openDirection = new Vector3[2];
        readonly float[] openAt = { -10f, -10f };
        readonly PalmStroke[] strokes={ new PalmStroke(),new PalmStroke() };
        float castReady, findHandsAt;
        void RecordStroke(Vector3 from,Vector3 dir)
        {
            if(Time.unscaledTime<castReady) return;
            sample.castOrigin=from; sample.castDirection=dir; sample.castSerial++;
            castReady=Time.unscaledTime+.22f;
        }
        bool SampleHand(int index, XRHand hand, Transform origin, bool prefer, out bool pinch)
        {
            pinch = false;
            if (!sample.tracked || !hand.isTracked || !hand.GetJoint(XRHandJointID.Wrist).TryGetPose(out var wrist))
            {
                strokes[index].Reset(); pulls[index].Reset(); openAt[index]=-10; switchPinchArmed[index]=false; return false;
            }
            Vector3 handPos = gate.frame.InverseTransformPoint(origin.TransformPoint(wrist.position));
            Vector3 palm = hand.GetJoint(XRHandJointID.Palm).TryGetPose(out var joint)
                ? gate.frame.InverseTransformPoint(origin.TransformPoint(joint.position)) : handPos;
            Vector3 finger = palm, forward = (palm - handPos).normalized;
            bool aimed = hand.GetJoint(XRHandJointID.IndexProximal).TryGetPose(out var knuckle)
                    & hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out var tip);
            bool raised = palm.y >= sample.eye.y - .40f;
            bool switching=false;
            if (aimed)
            {
                // Keep the pointing ray stable when the fingertip bends for the selection pinch.
                bool hasThumb=hand.GetJoint(XRHandJointID.ThumbTip).TryGetPose(out var thumb);
                float indexGap=hasThumb?Vector3.Distance(thumb.position,tip.position):float.PositiveInfinity;
                pinch = indexGap < .025f;
                if(raised && hasThumb && hand.GetJoint(XRHandJointID.MiddleTip).TryGetPose(out var middle))
                {
                    float middleGap=Vector3.Distance(thumb.position,middle.position);
                    switching=middleGap<.023f && indexGap>.035f;
                    if(middleGap>.038f)switchPinchArmed[index]=true;
                    else if(switching && switchPinchArmed[index])
                    { switchPinchArmed[index]=false; SwitchSpell(); }
                    else if(pinch)switchPinchArmed[index]=false;
                }
                else switchPinchArmed[index]=false;
                finger = gate.frame.InverseTransformPoint(origin.TransformPoint(tip.position));
                Vector3 axis = pinch && hand.GetJoint(XRHandJointID.IndexIntermediate).TryGetPose(out var mid)
                    ? mid.position - knuckle.position : tip.position - knuckle.position;
                forward = gate.frame.InverseTransformDirection(origin.TransformDirection(axis)).normalized;
                // Wider release threshold prevents a trembling thumb from releasing a bomb.
                ref var source=ref gripSources[index];
                source.valid=hasThumb && forward.sqrMagnitude>.5f;
                source.pressed=indexGap < (gripOwner==index ? .038f : .025f);
                source.palm=palm;
                source.aim=forward;
                source.startAim=Time.unscaledTime-openAt[index]<.16f ? openDirection[index] : forward;
            }
            else switchPinchArmed[index]=false;
            float now = Time.unscaledTime;
            if (aimed && !pinch && forward.sqrMagnitude > .5f)
            { openFinger[index]=finger; openDirection[index]=forward; openAt[index]=now; }
            if (raised && !pinch && !switching && strokes[index].Sample(handPos, sample.eye, now, out var thrust))
            { castingHand = index; RecordStroke(palm, thrust); prefer = true; }
            if (!raised || pinch || switching) strokes[index].Reset();
            if (pulls[index].Sample(handPos, sample.eye, now, pinch && raised))
            { sample.recallSerial++; castingHand = index; prefer = true; }
            if (prefer || pinch)
            {
                sample.palm = palm; sample.palmForward = forward; sample.palmValid = raised;
                if (aimed && forward.sqrMagnitude > .5f)
                { fingerHand = index; sample.finger = finger; sample.fingerForward = forward; sample.fingerValid = true; }
            }
            return true;
        }
        readonly List<XRHandSubsystem> hands = new List<XRHandSubsystem>();
        public HeadSample sample = new HeadSample();

        static readonly string[] Steps =
        {
            "Touch the UPPER LEFT corner of the lit picture",
            "Touch the UPPER RIGHT corner",
            "Touch the LOWER LEFT corner",
            "Touch the LOWER RIGHT corner",
            "Rest the controller on the DESK TOP",
            "Sit as you will play, then press",
            "Point BEHIND your chair at free floor",
            "Point at free floor BESIDE the desk",
            "Point at the CEILING above your head",
            "Rest the controller where something may LAND\n(on the floor or desk in front of you, not on yourself)",
        };

        public QuestSurvey(GateBoundary gate, Camera cam, Kit kit)
        {
            this.gate = gate; this.cam = cam;
            var label = new GameObject("Survey instructions");
            label.transform.SetParent(cam.transform, false);
            label.transform.localPosition = new Vector3(0, -0.12f, 0.7f);
            guide = label.AddComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            guide.font = font; label.GetComponent<MeshRenderer>().sharedMaterial = font.material;
            guide.anchor = TextAnchor.MiddleCenter; guide.alignment = TextAlignment.Center; guide.fontSize = 48; guide.characterSize = 0.0075f; guide.color = new Color(0.75f, 0.95f, 0.88f);
            var marker = kit.Mat("lamp_cold");
            tip = kit.Box(null, "Controller tip", Vector3.zero, Vector3.one * 0.012f, marker, Realm.RoomLayer, Realm.RoomLight, false);
            outline = Kit.Node(gate.frame, "Measured picture", Vector3.zero, Realm.RoomLayer);
            for (int i = 0; i < 4; i++) edges[i] = kit.Box(outline, "Edge", Vector3.zero, Vector3.one * 0.003f, marker, Realm.RoomLayer, Realm.RoomLight, false);
            outline.gameObject.SetActive(false);
            SubsystemManager.GetSubsystems(origins);
            SubsystemManager.GetSubsystems(hands);
            foreach (var o in origins) o.trackingOriginUpdated += OnOrigin;
        }

        void OnOrigin(XRInputSubsystem o) { step = 0; sample.tracked = false; }
        public void Dispose() { foreach (var o in origins) o.trackingOriginUpdated -= OnOrigin; }
        public bool ShortSurvey { get; set; }
        int RequiredSteps => ShortSurvey ? 6 : Steps.Length;
        public bool Complete => step >= RequiredSteps;

        public void Tick(bool connected, string linkState)
        {
            var headDevice = InputDevices.GetDeviceAtXRNode(XRNode.Head);
            var hand = InputDevices.GetDeviceAtXRNode(XRNode.RightHand);
            bool valid = headDevice.TryGetFeatureValue(CommonUsages.isTracked, out var tracked) && tracked && Application.isFocused;
            bool triggerAvailable = hand.TryGetFeatureValue(CommonUsages.triggerButton, out var trigger);
            bool down = triggerAvailable && trigger;
            bool reset = hand.TryGetFeatureValue(CommonUsages.secondaryButton, out var b) && b;
            if (reset && !resetHeld) { step = 0; outline.gameObject.SetActive(false); }
            resetHeld = reset;

            var origin = cam.transform.parent;
            bool posed = hand.TryGetFeatureValue(CommonUsages.devicePosition, out var pos) & hand.TryGetFeatureValue(CommonUsages.deviceRotation, out var rot);
            Vector3 point = posed ? origin.TransformPoint(pos) : Vector3.zero;
            Vector3 aim = posed ? origin.TransformDirection(rot * Vector3.forward) : Vector3.forward;
            tip.gameObject.SetActive(posed && !Complete);
            tip.position = point;

            string problem = null;
            if (!Complete && down && !held && valid && posed)
            {
                Vector3 headWorld = cam.transform.position;
                if (step < 4) corners[step] = point;
                if (step == 3)
                {
                    if (!gate.Calibrate(corners[0], corners[1], corners[2], corners[3], headWorld)) { step = 0; held = down; guide.text = "Those four points are not a rectangle facing you.\nMeasure the lit corners again."; return; }
                    Outline();
                }
                Vector3 local = gate.frame.InverseTransformPoint(point);
                Vector3 head = gate.frame.InverseTransformPoint(headWorld);
                float floor = sample.desk.y - 0.74f;
                switch (step)
                {
                    case 4: sample.desk = local; break;
                    case 5: sample.seat = head; break;
                    case 6: sample.behind = Floor(headWorld, aim, floor, 1.4f); if (Vector3.Distance(Flat(sample.behind), Flat(sample.seat)) < 0.7f) problem = "Too close to you. Point further back."; break;
                    case 7: sample.watch = Floor(headWorld, aim, floor, 1.2f); if (Vector3.Distance(Flat(sample.watch), Flat(sample.seat)) < 0.6f) problem = "Too close to you. Point further to the side."; break;
                    case 8: sample.ceiling = gate.frame.InverseTransformPoint(headWorld + aim.normalized * 1.1f); if (sample.ceiling.y < sample.seat.y + 0.5f) problem = "Aim higher, at the ceiling above you."; break;
                    case 9: sample.landing = local; if (Vector3.Distance(Flat(sample.landing), Flat(sample.seat)) < 0.35f) problem = "Too close to your body. Choose a point further in front."; break;
                }
                if (problem == null) step++;
            }
            held = down;
            if (Complete && outline.gameObject.activeSelf) outline.gameObject.SetActive(false);
            guide.text = problem ?? (!Complete ? "ROOM SURVEY  " + (step + 1) + " / " + RequiredSteps + "\n" + Steps[step] + "\nRight trigger: record      B: start over"
                : connected ? "" : "Looking for BLACK GATE on this network...\nStart the PC game. It links by itself.\n" + linkState);
            if (!Complete) guide.text += "\n" + (connected ? "linked: " : "") + linkState;
            sample.size = gate.size;
            sample.tracked = valid && Complete;
            sample.eye = gate.frame.InverseTransformPoint(cam.transform.position);
            sample.forward = gate.frame.InverseTransformDirection(cam.transform.forward);
            // the right controller is the torch and the hand the Imitator copies
            sample.handValid = posed;
            if (posed) { sample.hand = gate.frame.InverseTransformPoint(point); sample.handForward = gate.frame.InverseTransformDirection(aim); }
            gripSources[0].valid=gripSources[1].valid=false;
            gripSources[2].valid=sample.tracked && posed && triggerAvailable &&
                hand.TryGetFeatureValue(CommonUsages.isTracked,out var controllerTracked) && controllerTracked;
            gripSources[2].pressed=down;
            gripSources[2].palm=sample.hand;
            gripSources[2].aim=gripSources[2].startAim=sample.handForward;
            sample.fingerValid = false;
            sample.palmValid = sample.tracked && posed;
            sample.palm = sample.hand; sample.palmForward = sample.handForward;
            bool grip = hand.TryGetFeatureValue(CommonUsages.gripButton, out var gripped) && gripped;
            if (sample.tracked && posed && grip && !gripHeld) sample.recallSerial++;
            gripHeld = grip;
            bool switchButton=hand.TryGetFeatureValue(CommonUsages.primaryButton,out var primaryDown) && primaryDown;
            if(sample.tracked && posed && switchButton && switchButtonArmed)SwitchSpell();
            switchButtonArmed=sample.tracked && posed && !switchButton;
            bool pinched = false;
            if(sample.tracked && posed && down && !triggerHeld) RecordStroke(sample.hand,sample.handForward);
            triggerHeld=down;
            if(hands.Count==0 && Time.unscaledTime>=findHandsAt)
            {
                SubsystemManager.GetSubsystems(hands);
                findHandsAt=Time.unscaledTime+1;
            }
            bool sampled=false;
            foreach (var subsystem in hands)
            {
                if (!subsystem.running) continue;
                int first = castingHand;
                bool primary = SampleHand(first, first == 0 ? subsystem.rightHand : subsystem.leftHand, origin, true, out bool pinchFirst);
                bool other = SampleHand(1-first, first == 0 ? subsystem.leftHand : subsystem.rightHand, origin, !primary || !sample.palmValid, out bool pinchOther);
                pinched = pinchFirst || pinchOther;
                sampled = true;
                if (primary || other) break;
            }
            if (!sampled)
                for (int i = 0; i < 2; i++) { strokes[i].Reset(); pulls[i].Reset(); switchPinchArmed[i]=false; }
            UpdateGrip();
            bool select = Complete && valid && (down || pinched);
            if (select && !selectionHeld)
            {
                sample.selectSerial++;
                sample.selectRayValid = down ? posed : sample.fingerValid;
                sample.selectOrigin = down ? sample.hand : sample.finger;
                sample.selectDirection = down ? sample.handForward : sample.fingerForward;
                // Closing a pinch bends the index finger. Commit the last open ray of
                // the selecting hand so the card does not change under the user's fingers.
                if (!down && Time.unscaledTime-openAt[fingerHand] < .16f)
                { sample.selectOrigin=openFinger[fingerHand]; sample.selectDirection=openDirection[fingerHand]; }
            }
            selectionHeld = select;
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        /// <summary>Where the controller's ray meets the floor, or a point a set distance along it if it never does.</summary>
        Vector3 Floor(Vector3 headWorld, Vector3 aim, float floorLocal, float fallback)
        {
            Vector3 o = gate.frame.InverseTransformPoint(headWorld), d = gate.frame.InverseTransformDirection(aim).normalized;
            Vector3 p = d.y < -0.05f ? o + d * ((floorLocal - o.y) / d.y) : o + d * fallback;
            if (Vector3.Distance(p, o) > 4f) p = o + d * 4f;
            p.y = floorLocal;
            return p;
        }

        void Outline()
        {
            outline.gameObject.SetActive(true);
            float w = gate.size.x, h = gate.size.y;
            edges[0].localPosition = new Vector3(0, h * 0.5f, 0); edges[0].localScale = new Vector3(w, 0.003f, 0.003f);
            edges[1].localPosition = new Vector3(0, -h * 0.5f, 0); edges[1].localScale = new Vector3(w, 0.003f, 0.003f);
            edges[2].localPosition = new Vector3(-w * 0.5f, 0, 0); edges[2].localScale = new Vector3(0.003f, h, 0.003f);
            edges[3].localPosition = new Vector3(w * 0.5f, 0, 0); edges[3].localScale = new Vector3(0.003f, h, 0.003f);
        }
    }
}
