using UnityEngine;

namespace BlackGate
{
    sealed partial class SpellRibbons
    {
        void DrawMoonGlaive(GateWire w)
        {
            var flight=w.rogue.glaive;
            if(flight==null || flight.thrownAt<0)return;
            float age=w.cueTime-flight.thrownAt;
            if(age<0)return;
            Color ink=Ink(SpellKind.Glaive);
            if(flight.caughtAt>=flight.thrownAt)
            {
                float catchAge=w.cueTime-flight.caughtAt;
                if(catchAge>=0 && catchAge<.26f)
                    Seal(flight.dock,Vector3.back,.021f+catchAge*.15f,catchAge*7,Gold,1-catchAge/.26f,5);
                return;
            }
            if(age>RogueRun.GlaiveDuration+RogueRun.GlaiveCatchTime)return;
            float u=Mathf.Clamp01(age/RogueRun.GlaiveDuration);
            Vector3 center=flight.Position(u);
            Chorus(center,eye-center,.032f,age*11,.95f);
            var facing=eye-center;
            if(facing.sqrMagnitude<.00001f)return;
            Basis(facing.normalized,out var x,out var y);
            float spin=age*20f;
            Vector3 a=x*Mathf.Cos(spin)+y*Mathf.Sin(spin), b=-x*Mathf.Sin(spin)+y*Mathf.Cos(spin);
            float radius=RogueRun.GlaiveRadius;
            const int segments=20;
            for(int i=0;i<segments;i++)
            {
                float f=i/(float)segments, g=(i+1f)/segments;
                float left=Mathf.Lerp(-2.26f,2.26f,f), right=Mathf.Lerp(-2.26f,2.26f,g);
                Vector3 p=a*Mathf.Cos(left)+b*Mathf.Sin(left), q=a*Mathf.Cos(right)+b*Mathf.Sin(right);
                float thickness=.39f*Mathf.Sin(f*Mathf.PI), next=.39f*Mathf.Sin(g*Mathf.PI);
                Quad(center+p*radius,center+q*radius,center+q*radius*(1-next),center+p*radius*(1-thickness),ink,false);
                Line(center+p*radius,center+q*radius,.0014f,Pearl);
            }
            Glow(center+a*radius*.75f,.009f,Gold);
            for(int i=0;i<corePath.Length;i++)
            {
                float v=Mathf.Max(0,(age-.13f*(1-i/(float)(corePath.Length-1)))/RogueRun.GlaiveDuration);
                corePath[i]=flight.Position(v);
            }
            Strip(corePath,.0075f,ink,.74f);
            if(flight.throughGlass)
            {
                GlaiveCrossing(flight.entry,age-RogueRun.GlaiveDuration*.25f,ink);
                GlaiveCrossing(flight.exit,age-RogueRun.GlaiveDuration*.75f,Gold);
                LanternBloom(w,flight.entry,age-RogueRun.GlaiveDuration*.25f,1,ink);
                LanternBloom(w,flight.exit,age-RogueRun.GlaiveDuration*.75f,2,ink);
            }
            float catchGlow=Mathf.SmoothStep(0,1,(u-.52f)/.38f);
            if(catchGlow>.001f)
                Seal(flight.dock,Vector3.back,.041f-.013f*catchGlow,age*-4,Gold,catchGlow*.85f,4);
        }

        void GlaiveCrossing(Vector3 p,float age,Color ink)
        {
            if(age<0 || age>=.21f)return;
            float f=age/.21f;
            Seal(p+Vector3.back*.002f,Vector3.back,.014f+f*.037f,f*1.2f,ink,1-f,3);
            Seal(p+Vector3.forward*.002f,Vector3.back,.011f+f*.028f,-f,ink,1-f,3);
        }
    }
}
