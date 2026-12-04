using UnityEngine;

namespace BlackGate
{
    sealed partial class SpellRibbons
    {
        // The host transmits three anchors in calibrated metres: the source, the
        // exact piece of glass opened by the gesture, and the receiver. Neither
        // eye retraces the shot or independently decides which enemy was caught.
        void Threshold(GateWire w,RogueCast shot)
        {
            if(shot==null || !shot.hasSeam || shot.id==0)return;
            float elapsed=w.cueTime-shot.realmAt;
            if(elapsed<-.12f || elapsed>1.70f)return;
            var ink=Ink(shot.spell);
            float margin=Mathf.Min(screen.x*.5f-Mathf.Abs(shot.seam.x),screen.y*.5f-Mathf.Abs(shot.seam.y));
            float aperture=Mathf.Min(Mathf.Min(screen.y*.28f,.14f),Mathf.Max(.011f,margin*.92f));
            switch(shot.spell)
            {
                case SpellKind.Lance: Reel(w,shot,elapsed,aperture,ink);break;
                case SpellKind.Nova: Fold(w,shot,elapsed,aperture,ink);break;
                case SpellKind.Aegis: Reflect(shot,elapsed,aperture,ink);break;
                default: Conduct(shot,elapsed,aperture,ink);break;
            }
        }

        void Facet(Vector3 a,Vector3 b,Vector3 c,Color ink)
        {
            if(ink.a<.008f)return;
            int n=vertices.Count;
            vertices.Add(a);vertices.Add(b);vertices.Add(c);
            var dye=(Color32)ink;
            colors.Add(dye);colors.Add(dye);colors.Add(dye);
            uv.Add(new Vector2(0,6));uv.Add(new Vector2(1,6));uv.Add(new Vector2(0,7));
            tris.Add(n);tris.Add(n+1);tris.Add(n+2);
        }

        // Four bevelled faces give the runes, hook barbs and shield fragments
        // volume when viewed from the side of the physical screen.
        void Crystal(Vector3 tip,Vector3 heel,Vector3 halfWidth,Vector3 ridge,Color ink, float opacity)
        {
            var waist=Vector3.Lerp(tip,heel,.56f);
            var high=waist+ridge;
            Facet(tip,waist+halfWidth,high,Alpha(Color.Lerp(ink,Pearl,.53f),opacity));
            Facet(high,waist+halfWidth,heel,Alpha(ink,opacity*.77f));
            Facet(tip,high,waist-halfWidth,Alpha(ink,opacity*.94f));
            Facet(high,heel,waist-halfWidth,Alpha(Color.Lerp(ink,new Color(.08f,.055f,.14f),.46f),opacity));
        }

        static Vector3 XY(float angle)=>new Vector3(Mathf.Cos(angle),Mathf.Sin(angle),0);

        // Decorations contract into the exact seam at the same time on both displays.
        static Vector3 Route(RogueCast shot,float u)
        {
            if(u<.5f)return Vector3.Lerp(shot.realmFrom,shot.seam,u*2);
            return Vector3.Lerp(shot.seam,shot.realmTo,(u-.5f)*2);
        }

        void Iris(Vector3 seam,float radius,float phase,float power,Color ink,int count)
        {
            if(power<=.01f || radius<.001f)return;
            float reach=radius*(.62f+.38f*power);
            for(int i=0;i<count;i++)
            {
                float a=phase+i*Tau/count, b=a+Tau/count*.81f;
                Vector3 radial=XY(a),edge=XY(b);
                var heel=seam+radial*(reach*1.02f)+Vector3.back*.012f*power;
                var tip=seam+edge*(reach*.86f)+Vector3.forward*.006f*power;
                Crystal(tip,heel,(radial+edge).normalized*reach*.075f,Vector3.back*reach*.065f,ink,power*.94f);
                Arc(seam+Vector3.forward*.008f,Vector3.right,Vector3.up,reach*.78f,
                    a+.06f,Tau/count*.69f,6,.0021f*power,Alpha(Pearl,.76f*power));
                if(i%2==0)Glow(heel,.012f*power,Alpha(ink,power));
            }
        }

        RogueEnemy Travelling(RogueRun run,RogueCast shot,float t)
        {
            RogueEnemy closest=null;float best=float.PositiveInfinity;
            foreach(var e in run.enemies)
            {
                if(e==null || e.state!=RogueEnemyState.Returning || t<e.at || t>e.at+e.duration ||
                   Mathf.Abs(e.at-shot.realmAt)>.16f || (e.via-shot.seam).sqrMagnitude>.0056f)continue;
                float distance=(e.start-shot.realmFrom).sqrMagnitude;
                if(distance<best){best=distance;closest=e;}
            }
            return closest;
        }

        void Reel(GateWire w,RogueCast shot,float elapsed,float radius,Color ink)
        {
            const float duration=RogueRun.HarpoonFlight;
            float u=Mathf.Clamp01(elapsed/duration);
            float tension=Ease.InOut(-.10f,.075f,elapsed)*(1-Ease.InOut(.68f,.87f,elapsed));
            Iris(shot.seam,radius*.80f,u*2.4f,tension,ink,8);
            if(tension>.01f)
            {
                var caught=Travelling(w.rogue,shot,w.cueTime);
                var head=caught!=null?caught.Position(w.cueTime):Route(shot,Mathf.SmoothStep(0,1,u));
                // Flat and edge-on links alternate as the chain runs through the
                // winch. Stop precisely at the moving captive, not its old hit point.
                bool outside=head.z<0;
                for(int half=0;half<(outside?2:1);half++)
                {
                    var a=half==0?shot.realmTo:shot.seam;
                    var b=half==0 && outside?shot.seam:head;
                    var axis=b-a;float len=axis.magnitude;
                    if(len<.003f)continue;
                    var dir=axis/len;Basis(dir,out var x,out var y);
                    Line(a,b,.0040f*tension,Alpha(ink,.82f*tension));
                    int links=Mathf.Clamp(Mathf.CeilToInt(len/.027f),1,23);
                    for(int j=0;j<links;j++)
                    {
                        float phase=(j+.50f)/links;
                        var pos=Vector3.Lerp(a,b,phase);
                        var side=j%2==0?x:(x*.26f+y*.96f);
                        Arc(pos,dir,side*.50f,Mathf.Min(.018f,len/links*.58f),0,Tau,10,
                            .0027f*tension,Alpha(j%3==0?Pearl:ink,.97f*tension));
                    }
                }
                float width=caught!=null?caught.radius*1.25f:radius*.44f;
                var forward=shot.seam-head;
                if(forward.sqrMagnitude<.0001f)forward=Vector3.forward;
                forward.Normalize();Basis(forward,out var xAxis,out var yAxis);
                for(int j=0;j<3;j++)
                {
                    float a=j*Tau/3+u*2;
                    var radial=xAxis*Mathf.Cos(a)+yAxis*Mathf.Sin(a);
                    var side=yAxis*Mathf.Cos(a)-xAxis*Mathf.Sin(a);
                    Crystal(head+radial*width*.64f-forward*width*.62f,head+radial*width*1.32f+forward*width*.60f,
                        side*width*.29f,radial*width*.18f,ink,tension);
                }
            }
            Shockwave(shot.realmTo,elapsed-duration,radius*1.28f,ink,shot.id);
        }

        void Fold(GateWire w,RogueCast shot,float elapsed,float radius,Color ink)
        {
            const float duration=RogueRun.CollapseFlight;
            float u=Mathf.Clamp01(elapsed/duration);
            float power=Ease.InOut(-.1f,.14f,elapsed)*(1-Ease.InOut(.75f,1.06f,elapsed));
            Iris(shot.seam,radius*(1.36f-.49f*u),-2.8f*u,power,ink,12);
            if(power>.01f)
            {
                // A hollow volume tapering into the screen. Spokes sweep around
                // the actual room endpoint before their ribbons curl into the throat.
                Vector3 mouth=shot.realmFrom;
                float bore=Mathf.Min(radius*1.58f,.182f);
                for(int ribbon=0;ribbon<6;ribbon++)
                {
                    for(int i=0;i<corePath.Length;i++)
                    {
                        float f=i/(float)(corePath.Length-1);
                        float a=ribbon*Tau/6+f*3.7f-u*5.4f;
                        var p=Vector3.Lerp(mouth,shot.seam,f)+XY(a)*(bore*(1-f)+radius*.44f*f);
                        corePath[i]=p;
                    }
                    FoldCurtain(shot,mouth,bore,radius,u,ribbon,power);
                    Strip(corePath,.009f*power,Color.Lerp(ink,Lilac,ribbon%2*.70f),.74f*power);
                    Strip(corePath,.0023f*power,Pearl,.74f*power);
                }
                for(int i=0;i<19;i++)
                {
                    float f=Mathf.Repeat(u*1.48f+Hash(i+shot.id),1);
                    float a=Tau*Hash(i*7+shot.id)+f*4f-u*3.3f;
                    Vector3 radial=XY(a),side=XY(a+Mathf.PI*.5f);
                    var p=Vector3.Lerp(mouth,shot.seam,f)+radial*Mathf.Lerp(bore*1.24f,radius*.41f,f);
                    float width=Mathf.Sin(f*Mathf.PI)*power;
                    Crystal(p+side*.016f*width,p-side*.012f*width,radial*.006f*width,Vector3.back*.005f*width,
                        i%3==0?Pearl:ink,width);
                }
                var captive=Travelling(w.rogue,shot,w.cueTime);
                if(captive!=null)
                {
                    var core=captive.Position(w.cueTime);
                    Glow(core+Vector3.down*captive.radius,.024f*power,Alpha(Lilac,.64f*power));
                }
            }
            float outAge=elapsed-duration;
            if(outAge>=0 && outAge<.49f)
            {
                var inside=shot.realmTo;
                var p=Vector3.Lerp(shot.seam,inside,Mathf.Clamp01(outAge/.13f));
                Glow(p,.054f*(1-outAge/.49f),Alpha(Pearl,.88f));
                Shockwave(inside,outAge,.19f,ink,shot.id);
                Eject(inside,outAge,radius*1.48f,ink,shot.id,11);
            }
        }

        // A curved curtain carries streaks of light over the funnel itself.
        // Its centre is open so the captured bodies remain legible in motion.
        void FoldCurtain(RogueCast shot,Vector3 mouth,float bore,float throat,float u,int ribbon,float opacity)
        {
            int start=vertices.Count;
            for(int i=0;i<corePath.Length;i++)
            {
                float f=i/(float)(corePath.Length-1);
                float a=ribbon*Tau/6+f*3.7f-u*5.4f;
                float r=Mathf.Lerp(bore,throat*.44f,f);
                var centre=Vector3.Lerp(mouth,shot.seam,f);
                float width=.28f+.43f*Mathf.Sin(Mathf.PI*f);
                var ink=Color.Lerp(Lilac,new Color(1,.53f,.83f),Mathf.SmoothStep(0,1,f));
                for(int edge=0;edge<3;edge++)
                {
                    float v=edge*.5f;
                    vertices.Add(centre+XY(a+width*(v-.08f))*r*(1-.075f*Mathf.Sin(v*Mathf.PI)));
                    float alpha=edge==1?.94f:.35f;
                    colors.Add((Color32)Alpha(ink,opacity*alpha*(.42f+.58f*Mathf.Sin(f*Mathf.PI))));
                    uv.Add(new Vector2(f+ribbon*.16f,4+v));
                }
                if(i==0)continue;
                int last=start+(i-1)*3;
                for(int edge=0;edge<2;edge++)
                {
                    int j=last+edge;
                    tris.Add(j);tris.Add(j+1);tris.Add(j+3);
                    tris.Add(j+1);tris.Add(j+4);tris.Add(j+3);
                }
            }
        }

        void Reflect(RogueCast shot,float elapsed,float radius,Color ink)
        {
            const float strike=RogueRun.DischargeFlight;
            float u=elapsed/strike;
            float power=Ease.InOut(-.055f,.045f,elapsed)*(1-Ease.InOut(.19f,.42f,elapsed));
            Iris(shot.seam,radius*.77f,-u*.39f,power,ink,6);
            if(elapsed>=0 && elapsed<.32f)
            {
                var front=shot.realmTo-shot.realmFrom;
                if(front.sqrMagnitude<.0001f)return;
                front.Normalize();Basis(front,out var x,out var y);
                for(int i=0;i<7;i++)
                {
                    float k=Mathf.Clamp01(u-(i%3)*.052f);
                    var p=Route(shot,k);
                    float a=i*Tau/6+k*.9f;
                    var radial=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                    var side=y*Mathf.Cos(a)-x*Mathf.Sin(a);
                    float scale=1-Ease.InOut(.22f,.32f,elapsed);
                    float spread=(i==6?0:1)*(.063f*(1-k)+radius*.60f*Mathf.Sin(k*Mathf.PI));
                    // Hexagonal mirror facets travel edge-first as a single folded shield.
                    p+=radial*spread*Mathf.Clamp01(Mathf.Abs(p.z)/.045f);
                    Crystal(p+front*.031f*scale,p-front*.026f*scale,side*.017f*scale,radial*.015f*scale,
                        i%2==0?ink:Pearl,scale);
                    if(k>.04f)Line(Route(shot,Mathf.Max(0,k-.20f))+radial*spread*.57f,p,.004f*scale,Alpha(ink,.72f*scale));
                }
            }
            Eject(shot.realmTo,elapsed-strike,radius*1.36f,ink,shot.id,9);
        }

        void Eject(Vector3 centre,float elapsed,float radius,Color ink,int seed,int count)
        {
            if(elapsed<0 || elapsed>.46f)return;
            float u=elapsed/.46f, fade=1-u;
            for(int i=0;i<count;i++)
            {
                float a=Tau*i/count+seed;
                var radial=(XY(a)+Vector3.forward*(Hash(i+seed)-.41f)).normalized;
                var tip=centre+radial*(.009f+radius*(1-fade*fade)) + Vector3.down*(u*u*.027f);
                Crystal(tip,tip-radial*.038f*fade,XY(a+Mathf.PI*.5f)*.008f*fade,
                    Vector3.back*.006f*fade,i%3==0?Pearl:ink,fade);
            }
        }

        void Conduct(RogueCast shot,float elapsed,float radius,Color ink)
        {
            if(elapsed<-.10f || elapsed>.68f)return;
            float impact=shot.spell==SpellKind.Mine?RogueRun.DischargeFlight:.21f;
            float u=Mathf.Clamp01(elapsed/impact);
            float power=Ease.InOut(-.10f,.06f,elapsed)*(1-Ease.InOut(.19f,.48f,elapsed));
            Iris(shot.seam,radius*.60f,.40f*u,power,ink,shot.spell==SpellKind.Frost?6:5);
            if(elapsed>=0 && elapsed<.45f)
            {
                switch(shot.spell)
                {
                    case SpellKind.Chain:
                        Branch(shot.realmFrom,shot.seam,elapsed,shot.id,ink);
                        if(elapsed>.065f)Branch(shot.seam,shot.realmTo,elapsed-.065f,shot.id+11,ink);
                        Fork(shot.realmFrom,shot.seam,elapsed,shot.id,ink);
                        if(elapsed>.065f)Fork(shot.seam,shot.realmTo,elapsed-.065f,shot.id+11,ink);
                        Glow(shot.seam,.032f*power,Alpha(Pearl,power));
                        break;
                    case SpellKind.Frost:
                        FrostBridge(shot,u,power,ink);
                        break;
                    case SpellKind.Fan:
                        for(int j=-1;j<=1;j++)
                        {
                            FlightRibbon(shot,u,j,.23f,power,ink);
                            var p=Route(shot,u)+Vector3.right*(j*.055f*Mathf.Sin(u*Tau));
                            Glow(p,.017f*power,Alpha(Gold,power));
                        }
                        break;
                    case SpellKind.Mine:
                        FlightRibbon(shot,u,0,.34f,power,ink);
                        var shell=Route(shot,u);
                        Crystal(shell+Vector3.forward*.030f,shell-Vector3.forward*.032f,
                            Vector3.right*.018f,Vector3.up*.023f,ink,power);
                        break;
                    case SpellKind.Leech:
                        FlightRibbon(shot,u,0,.36f,power,Lilac);
                        for(int j=0;j<5;j++)
                        {
                            float p=Mathf.Clamp01(elapsed/impact-j*.09f);
                            var pos=Route(shot,p);
                            var dir=Route(shot,Mathf.Min(1,p+.03f))-Route(shot,Mathf.Max(0,p-.03f));
                            if(dir.sqrMagnitude<.000001f)continue;
                            dir.Normalize();Basis(dir,out var x,out var y);
                            float k=j*2.4f+p*6;
                            pos+=(x*Mathf.Sin(k)+y*Mathf.Cos(k))*(.025f*Mathf.Sin(p*Tau));
                            Crystal(pos+dir*.012f,pos-dir*.032f,x*.009f,y*.009f,ink,power);
                            Glow(pos,.018f,Alpha(ink,power));
                        }
                        break;
                    case SpellKind.Ember:
                        FlightRibbon(shot,u,0,.37f,power,ink);
                        for(int j=0;j<10;j++)
                        {
                            float p=Mathf.Clamp01(elapsed/impact-j*.027f);
                            var c=Route(shot,p);
                            float a=j*2.40f+p*5.6f;
                            c+=XY(a)*(.058f*Mathf.Sin(p*Tau)*Hash(j+shot.id));
                            var heel=Route(shot,Mathf.Max(0,p-.10f));
                            Crystal(c,heel,XY(a+1.57f)*.010f*power,Vector3.up*.007f,
                                j%3==0?Gold:ink,power);
                            Glow(c,.021f*power,Alpha(ink,.69f*power));
                        }
                        break;
                }
            }
            if(shot.spell==SpellKind.Mine)
                Shockwave(shot.realmTo,elapsed-impact,radius*1.45f,ink,shot.id);
            if(shot.spell==SpellKind.Frost || shot.spell==SpellKind.Ember || shot.spell==SpellKind.Mine)
                Eject(shot.realmTo,elapsed-impact,radius,ink,shot.id,8);
            else if(shot.spell!=SpellKind.Chain)Burst(shot.realmTo,elapsed-impact,shot.id,ink,.70f);
        }

        void Fork(Vector3 source,Vector3 target,float elapsed,int seed,Color ink)
        {
            var axis=target-source;
            if(elapsed<0 || elapsed>.32f || axis.sqrMagnitude<.0001f)return;
            Basis(axis.normalized,out var x,out var y);
            float visible=Mathf.Clamp01(elapsed/.086f),fade=1-elapsed/.32f;
            Vector3 last=source;
            for(int j=1;j<=16;j++)
            {
                float f=j/16f*visible;
                var p=Vector3.Lerp(source,target,f);
                float deflect=.024f*Mathf.Sin(f*Mathf.PI)*Mathf.Clamp01(Mathf.Abs(p.z)/.03f);
                float a=(seed+j*2.4f)+Mathf.FloorToInt(elapsed/.048f)*1.38f;
                var radial=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                p+=radial*deflect;
                Line(last,p,.009f*fade,Alpha(ink,.54f*fade));
                Line(last,p,.0033f*fade,Alpha(Pearl,.95f*fade));
                if(j%4==2)
                {
                    var split=p+radial*deflect+axis*.033f;
                    Line(p,split,.0025f*fade,Alpha(Pearl,fade));
                    Line(split,split+axis*.068f-radial*deflect*.30f,.0016f*fade,Alpha(ink,fade));
                }
                last=p;
            }
        }

        void FlightRibbon(RogueCast shot,float u,int lane,float length,float opacity,Color ink)
        {
            for(int i=0;i<corePath.Length;i++)
            {
                float f=Mathf.Lerp(Mathf.Max(0,u-length),u,i/(float)(corePath.Length-1));
                var pos=Route(shot,f);
                // Each fan blade curves toward the same aperture at f=.5.
                pos.x+=lane*.055f*Mathf.Sin(f*Tau);
                corePath[i]=pos;
            }
            Strip(corePath,.010f,ink,opacity);Strip(corePath,.003f,Pearl,opacity*.9f);
        }

        void FrostBridge(RogueCast shot,float u,float power,Color ice)
        {
            FlightRibbon(shot,u,0,.68f,power,ice);
            for(int j=0;j<13;j++)
            {
                float p=(j+.5f)/13;
                if(p>u)break;
                var pos=Route(shot,p);
                var dir=Route(shot,p+.025f)-Route(shot,p-.025f);
                if(dir.sqrMagnitude<.000001f)continue;
                dir.Normalize();Basis(dir,out var x,out var y);
                float a=j*2.4f+shot.id;
                var radial=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                var side=y*Mathf.Cos(a)-x*Mathf.Sin(a);
                float k=power*Mathf.Clamp01((u-p)*12);
                float width=k*(.018f+.012f*Hash(j));
                // Ice grows from both sides of a single advancing fracture.
                Crystal(pos+radial*width*1.65f+dir*width,pos-radial*width*.18f,
                    side*width*.30f,dir*width*.20f,j%3==0?Pearl:ice,k);
            }
        }

        void ShieldPlates(Vector3 c,Vector3 normal,Vector3 x,Vector3 y,float radius,float power,Color ink)
        {
            for(int j=0;j<6;j++)
            {
                float a=Mathf.PI/6+j*Tau/6,b=a+Tau/6;
                var left=x*Mathf.Cos(a)+y*Mathf.Sin(a);
                var right=x*Mathf.Cos(b)+y*Mathf.Sin(b);
                var middle=(left+right).normalized;
                var ridge=c+middle*radius*.66f+normal*radius*.31f;
                var inner=c+middle*radius*.29f+normal*radius*.37f;
                Vector3 p0=c+left*radius*.94f,p1=c+right*radius*.94f;
                Facet(p0,p1,ridge,Alpha(ink,power*.38f));
                Facet(p0,ridge,inner,Alpha(ink,power*.20f));
                Facet(p1,inner,ridge,Alpha(Pearl,power*.22f));
                Line(inner,ridge,.0014f,Alpha(Pearl,power*.84f));
            }
        }

        void TripLantern(Vector3 mine,float age,float pulse,Color ink)
        {
            // The visible float sits exactly over CheckMine's real-room sensor.
            var sensor=mine+Vector3.back*.17f;
            Line(mine,sensor,.0018f,Alpha(ink,.63f));
            float bead=Mathf.Repeat(age*.76f,1);
            Glow(Vector3.Lerp(sensor,mine,bead),.008f,Alpha(Pearl,.8f));
            for(int i=0;i<4;i++)
            {
                var radial=XY(i*Tau/4+age*.47f);
                var flank=new Vector3(-radial.y,radial.x,0);
                Crystal(sensor+radial*.022f,sensor-radial*.009f,flank*.008f,Vector3.back*.012f,ink,.85f);
                float start=i*Tau/4+age*.19f;
                Arc(sensor,Vector3.right,Vector3.up*.68f+Vector3.forward*.73f,
                    RogueRun.MineTriggerRadius,start,.25f,6,.0018f,Alpha(ink,.39f+.18f*pulse));
            }
            Glow(sensor,.020f+pulse*.007f,Alpha(ink,.84f));
        }

        public void FrostPrison(Vector3 point,float radius,float power)
        {
            for(int i=0;i<7;i++)
            {
                float a=Tau*i/7;
                var radial=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var side=Vector3.Cross(radial,Vector3.up);
                var basePoint=point+radial*radius*.72f-Vector3.up*radius*.65f;
                Crystal(basePoint+radial*radius*.43f+Vector3.up*radius*(1.14f+.3f*(i%2)),basePoint,
                    side*radius*.21f,radial*radius*.15f,Ice,power*.77f);
            }
        }
    }
}
