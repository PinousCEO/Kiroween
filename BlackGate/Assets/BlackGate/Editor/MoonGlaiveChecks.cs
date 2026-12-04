using UnityEngine;

namespace BlackGate.EditorTools
{
    public static partial class RogueRuleChecks
    {
        static void VerifyMoonGlaiveAndFuse()
        {
            var head=HeadSample.Simulated();
            var run=StartWith(RogueAugment.Glaive);
            ArrangeTargets(run);
            var ghost=run.enemies[0];
            foreach(var enemy in run.enemies)enemy.hp=enemy.maxHp=20;
            Vector3 palm=head.hand, target=ghost.Position(1);
            float before=run.mana;
            Require(!run.Cast(palm,Vector3.back,1,head) && run.mana==before,"empty off-glass throw keeps mana");
            Require(run.Cast(palm,target-palm,1,head) && run.glaive.throughGlass &&
                run.mana==before-RogueRun.Cost(SpellKind.Glaive),"moon glaive launched through calibrated screen");
            var blade=run.glaive;
            var snapshot=JsonUtility.FromJson<MoonGlaive>(JsonUtility.ToJson(blade));
            int transitions=0;
            for(int i=1;i<=64;i++)
            {
                Vector3 a=blade.Position((i-1)/64f), b=blade.Position(i/64f);
                Require((b-snapshot.Position(i/64f)).sqrMagnitude<.000001f,"both displays share the crescent curve");
                if((a.z>0)==(b.z>0))continue;
                var seam=Vector3.LerpUnclamped(a,b,-a.z/(b.z-a.z));
                Require(Mathf.Abs(seam.x)<=head.size.x*.5f && Mathf.Abs(seam.y)<=head.size.y*.5f,
                    "both blade crossings use the lit area");
                transitions++;
            }
            Require(transitions==2 && Vector3.Distance(blade.entry,blade.exit)>.05f,"distinct entrance and exit");
            Require(!run.CatchGlaive(1.4f),"cannot catch a blade in the archive");
            run.Step(1.9f,0,head);
            Require(ghost.hp==16,"one contact on outward leg and one on return");
            run.Step(1.9f,0,head);
            Require(ghost.hp==16,"repeated snapshot time cannot deal new damage");
            head.palmValid=true; head.palm=blade.dock;
            run.Step(2.06f,0,head);
            Require(blade.caughtAt>2 && run.mana==before-RogueRun.Cost(SpellKind.Glaive)+RogueRun.GlaiveRefund &&
                !run.CatchGlaive(2.07f),"tracked physical catch refunds once");

            var outside=StartWith(RogueAugment.Glaive);
            ArrangeTargets(outside);
            var escapee=outside.enemies[0];
            escapee.state=RogueEnemyState.Escaped;
            escapee.start=escapee.end=palm+new Vector3(.27f,0,-.15f);
            Require(outside.Cast(palm,escapee.Position(1)-palm,1,head) && !outside.glaive.throughGlass,
                "an aimed room enemy can be attacked beside the monitor");
            for(int i=0;i<=32;i++)Require(outside.glaive.Position(i/32f).z<0,"room throw stays in passthrough");
            outside.Step(2.4f,0,head);
            Require(!escapee.Active && !outside.CatchGlaive(2.4f),"expired room catch cannot refund mana");

            var mine=StartWith(RogueAugment.Mine);
            ArrangeTargets(mine);
            Require(mine.Cast(head.eye,-head.eye,1,head),"light an actual mine on the surveyed screen");
            float ready=mine.mineSetAt+RogueRun.MineArmDelay+.015f;
            float balance=mine.mana;
            mine.enemies[0].state=RogueEnemyState.Escaped;
            mine.enemies[0].start=mine.enemies[0].end=Vector3.back*.14f;
            mine.enemies[1].start=mine.enemies[1].end=Vector3.forward*.23f;
            Require(!mine.LightMineFuse(head.eye,Vector3.right,ready,head.size) &&
                !mine.LightMineFuse(head.eye,-head.eye,mine.mineSetAt,head.size),"fuse requires aim and arming");
            Require(mine.LightMineFuse(head.eye,-head.eye,ready,head.size) && mine.enemies[0].hp==2 &&
                mine.enemies[1].hp==4 && mine.mana==balance,"remote fuse blasts room first for no extra mana");
            mine.Step(ready+RogueRun.DischargeFlight+.01f,0,head);
            Require(mine.enemies[1].hp==2 && !mine.LightMineFuse(head.eye,-head.eye,ready+.32f,head.size),
                "fuse pulse arrives across the pane once");
        }
    }
}
