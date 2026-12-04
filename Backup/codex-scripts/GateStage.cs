using UnityEngine;
namespace BlackGate {
public sealed class GateStage {
    public readonly Transform chamber;
    readonly GateArt art;
    readonly Specimen[] actors=new Specimen[3];
    readonly GateBoundary gate;
    readonly Transform cracks, stain, deskMark, trace, chair, plate, drip;
    readonly AudioSource sound;
    readonly AudioClip scrape, impact;
    readonly TextMesh bayNumber, archiveLabel;
    readonly Transform instrument;
    int lastCue=-1,lastEntity=-1,lastGlyph=-1;
    public GateStage(GateBoundary gate,GateArt art){
        this.gate=gate;this.art=art;
        chamber=Specimen.Joint(gate.frame,"Archive chamber",Vector3.zero);
        var key=Specimen.Joint(chamber,"Inspection lamp",new Vector3(-1,2.9f,1)).gameObject.AddComponent<Light>();
        key.type=LightType.Directional;key.transform.rotation=Quaternion.LookRotation(new Vector3(.38f,-1,.55f));
        key.shadows=LightShadows.Soft;key.shadowStrength=.83f;key.shadowBias=.045f;key.shadowNormalBias=.025f;
        Block("Concrete",new Vector3(0,-.1f,3),new Vector3(7,.2f,8),0x334548);
        Block("Archive end wall",new Vector3(0,1.65f,6),new Vector3(7,3.3f,.12f),0x3c4748);
        for(int s=-1;s<=1;s+=2){
            Block("Side wall",new Vector3(s*3.42f,1.6f,2.9f),new Vector3(.12f,3.2f,7),0x283236);
            for(int j=0;j<7;j++){
                Block("Buttress",new Vector3(s*3.22f,1.5f,j),new Vector3(.21f,3,.18f),0x505959);
            }
        }
        for(int i=-2;i<=2;i++)Block("Slotted rear panel",new Vector3(i*1.36f,1.5f,5.87f),new Vector3(.032f,2.9f,.04f),0x142323);
        for(int j=0;j<2;j++){
            float x=j==0?-1.16f:1.16f;
            Block("Drain channel",new Vector3(x,.006f,3.22f),new Vector3(.12f,.014f,3.85f),0x272b29);
            for(int k=0;k<24;k++)art.Part(chamber,"Grate tooth",new Vector3(x,.023f,1.4f+k*.157f),new Vector3(.081f,.012f,.019f),0x474d48,2);
        }
        Block("Ceiling",new Vector3(0,3.17f,2.7f),new Vector3(6.85f,.15f,7.8f),0x1c2425);
        for(int k=0;k<3;k++){
            float z=1.42f+k*1.86f;
            Block("Steel lintel",new Vector3(0,2.96f,z),new Vector3(6.6f,.19f,.14f),0x475254);
            for(int sign=-1;sign<=1;sign+=2){
                Vector3 a=new Vector3(sign*3.10f,2.45f,z),b=new Vector3(sign*2.51f,2.94f,z);
                art.Beam(chamber,"Gusset",a,b,.079f,0x596264,2);
            }
        }
        for(int k=0;k<4;k++){
            float x=-2.66f+.116f*k;
            var duct=art.Beam(chamber,"Overhead steam line",new Vector3(x,2.78f,-.5f),new Vector3(x,2.78f,5.79f),.047f,0x645a48);
            duct.GetComponent<Renderer>().sharedMaterial=art.Surface("Iron",true);
            for(int j=0;j<4;j++)art.Beam(chamber,"Flange",new Vector3(x,2.78f,j*1.45f),new Vector3(x,2.78f,j*1.45f+.045f),.068f,0x50483b,2);
        }
        for(int k=0;k<3;k++)for(int j=0;j<10;j++){
            float x=-2.4f+j*.44f;
            Vector3 a=new Vector3(x,2.94f-.34f*Mathf.Sin(j*Mathf.PI/10),4.61f+k*.055f);
            Vector3 b=new Vector3(x+.44f,2.94f-.34f*Mathf.Sin((j+1)*Mathf.PI/10),a.z);
            art.Beam(chamber,"Suspended conduit",a,b,.011f,0x1e2221);
        }
        Block("Lamp housing",new Vector3(-.68f,2.79f,2.7f),new Vector3(1.3f,.105f,.36f),0x363a36);
        for(int j=0;j<2;j++){
            var tube=art.Beam(chamber,"Mercury tube",new Vector3(-1.24f,2.705f,2.64f+j*.14f),new Vector3(-.12f,2.705f,2.64f+j*.14f),.018f,0xeeecd0);
            tube.GetComponent<Renderer>().sharedMaterial.SetFloat("_Glow",3);
        }
        Block("Service hatch",new Vector3(1.83f,1.03f,5.72f),new Vector3(1.15f,2.04f,.14f),0x47504a);
        for(int j=0;j<7;j++)Block("Vent louver",new Vector3(1.84f,1.61f+j*.044f,5.625f),new Vector3(.67f,.019f,.035f),0x202b2d);
        Block("Door handle",new Vector3(1.46f,1.05f,5.57f),new Vector3(.15f,.038f,.09f),0x80857b);
        var lamp=art.Part(chamber,"Access lamp",new Vector3(2.58f,1.49f,5.71f),new Vector3(.039f,.073f,.025f),0xfa5636);
        lamp.GetComponent<Renderer>().sharedMaterial.SetFloat("_Glow",2);
        bayNumber=Stencil(new Vector3(-2.67f,2.30f,5.61f),"01",.115f,new Color(.43f,.43f,.34f));
        archiveLabel=Stencil(new Vector3(-2.63f,1.35f,5.61f),"OBSERVATION WARD",.025f,new Color(.54f,.56f,.48f));
        instrument=Specimen.Joint(chamber,"Evidence plinth",new Vector3(0,0,3.4f));
        for(int k=0;k<3;k++)art.Part(instrument,"Basalt course",new Vector3(0,.055f+k*.11f,0),new Vector3(.61f-k*.06f,.108f,.48f-k*.035f),0x596260,2).GetComponent<Renderer>().sharedMaterial=art.Surface("Plaster",true);
        chair=Specimen.Joint(chamber,"Restraint chair",new Vector3(0,0,3.4f));
        art.Part(chair,"Seat",new Vector3(0,.47f,0),new Vector3(.37f,.09f,.34f),0x736357,2);
        art.Part(chair,"Back",new Vector3(0,.83f,.24f),new Vector3(.37f,.8f,.065f),0x625b52,2);
        for(int i=0;i<4;i++)art.Beam(chair,"Chair leg",new Vector3(i%2==0?-.21f:.21f,0,i<2?-.16f:.16f),new Vector3(i%2==0?-.20f:.20f,.46f,i<2?-.16f:.16f),.027f,0x989785);
        plate=Block("Etched plate",new Vector3(0,.64f,2.6f),new Vector3(.55f,.13f,.27f),0xac9272);
        for(int i=0;i<3;i++)actors[i]=new Specimen(art,gate.frame,i);
        cracks=Specimen.Joint(gate.frame,"Glass fracture",Vector3.zero);
        for(int i=0;i<9;i++){
            float a=i*2.399f;var p=new Vector3(Mathf.Cos(a)*.033f,Mathf.Sin(a)*.024f,-.0004f);
            art.Beam(cracks,"Fissure",Vector3.zero,p,.0013f,0xd7ddcb);
            art.Beam(cracks,"Splinter",p,p*1.9f+new Vector3(.009f,0,-.009f),.002f,0xb1c8c6,1);
        }
        stain=Specimen.Joint(gate.frame,"Surface stain",Vector3.zero);
        drip=Specimen.Joint(gate.frame,"Bezel runoff",Vector3.zero);
        for(int k=0;k<3;k++){
            Vector3 a=new Vector3(.024f+k*.008f,-.04f,-.002f);
            art.Beam(drip,"Glass rivulet",a,new Vector3(a.x+.003f,-.153f,-.003f),.0017f,0x68211f);
            art.Beam(drip,"Bezel contact",new Vector3(a.x+.003f,-.153f,-.003f),new Vector3(a.x,-.168f,-.012f),.0025f,0x85342b);
        }
        for(int i=0;i<9;i++)art.Part(stain,"Coagulation",new Vector3(Mathf.Sin(i*2.3f)*.021f,-i*.006f,-.001f),new Vector3(.009f+i*.001f,.024f,.001f),0x782722);
        deskMark=Specimen.Joint(gate.frame,"Contact residue",Vector3.zero);
        for(int i=0;i<5;i++)art.Part(deskMark,"Claw mark",new Vector3(i*.009f,0,i*.003f),new Vector3(.002f,.002f,.038f),0x913931);
        trace=art.Part(gate.frame,"Tracking mark",Vector3.zero,Vector3.one*.025f,0xecc98b,1);
        sound=Specimen.Joint(gate.frame,"Point source",Vector3.zero).gameObject.AddComponent<AudioSource>();
        sound.spatialBlend=1;sound.rolloffMode=AudioRolloffMode.Linear;sound.maxDistance=8;sound.minDistance=.55f;
        scrape=Noise(false);impact=Noise(true);
    }
    Transform Block(string label,Vector3 p,Vector3 dims,int color){
        var t=art.Part(chamber,label,p,new Vector3(dims.x*.7071f,dims.y,dims.z*.7071f),color,2);
        string surface=label=="Concrete"?"Slab":label.Contains("wall")||label=="Ceiling"?"Plaster":"Iron";
        t.GetComponent<Renderer>().sharedMaterial=art.Surface(surface,true);
        if(label=="Ceiling"||label=="Side wall")t.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        return t;
    }
    TextMesh Stencil(Vector3 position,string value,float size,Color tint){
        var t=Specimen.Joint(chamber,"Wall stencil",position);
        var text=t.gameObject.AddComponent<TextMesh>();text.text=value;text.characterSize=size;text.fontSize=65;text.color=tint;text.anchor=TextAnchor.UpperLeft;
        return text;
    }
    static AudioClip Noise(bool hit){
        int n=hit?13000:22000;var data=new float[n];uint seed=351;float smooth=0;
        for(int i=0;i<n;i++){seed=1664525*seed+1013904223;
            float t=i/22050f; smooth=Mathf.Lerp(smooth,(seed>>8)/8388608f-1,.12f);
            data[i]=(hit?.48f*Mathf.Sin(2*Mathf.PI*(77*t-20*t*t))+.6f*smooth:smooth*(.4f+.6f*Mathf.Abs(Mathf.Sin(t*39))))*Mathf.Exp(-t*(hit?9:2))*Mathf.Min(1,t*90);
        }
        var clip=AudioClip.Create(hit?"Glass strike":"Stone drag",n,1,22050,false);clip.SetData(data,0);return clip;
    }
    public void Draw(GateWire w,bool room,bool simulatedSide,bool cell,Vector3 prisonPos,float width){
        var cue=(Cue)w.cue;
        bool cross=cue==Cue.Exit||cue==Cue.Return;
        int i=w.entity;
        bool resident=w.glyph>=10;
        bool inspection=cell&&!room&&!cross;
        Shader.SetGlobalFloat("_ArchiveView",inspection?1:0);
        if(i!=lastEntity&&i>=0){bayNumber.text=(i+1).ToString("00");archiveLabel.text=new[]{"LITHIC ARCHIVE","INTERVIEW WARD","SERVICE VOID"}[i];}
        instrument.gameObject.SetActive(i==0);
        bool approach=cue==Cue.Exit && w.elapsed<.55f;
        chamber.gameObject.SetActive(inspection||(!room&&approach));
        chair.gameObject.SetActive(i==1);plate.gameObject.SetActive(i==2);
        float phase=GateBoundary.Phase(w.elapsed);
        if(cue==Cue.Return)phase=1-phase;
        bool onGlass=cross && (i!=0 || cue==Cue.Return);
        bool cut=onGlass && !approach && phase<.78f;
        gate.Clip(cut?(room?-1:1):0);
        bool appear=onGlass || (room?(resident || cue==Cue.Edge || cue==Cue.Desk || (i==0 && cross && phase>.45f)):inspection&&!resident && i!=2);
        if(room&&i==2&&cue==Cue.Trail&&w.glyph%10<2)appear=false;
        if(onGlass&&!cut&&!room&&!approach)appear=false;
        if(approach&&room)appear=false;
        if(i==0&&cue==Cue.Exit&&!room)appear=phase<.45f;
        for(int k=0;k<actors.Length;k++){
            bool dormant=room&&!cut&&i!=k&&(w.roomMask&(1<<k))!=0;
            actors[k].root.gameObject.SetActive((k==i&&appear)||dormant);
            if(dormant){
                var actor=actors[k];actor.root.localScale=Vector3.one*.38f;
                actor.root.localPosition=k==0?w.behind:k==1?w.desk+Vector3.up*.19f:w.landing+Vector3.up*.14f;
            }
        }
        if(i>=0 && appear){
            var a=actors[i];Vector3 pos=onGlass?gate.Crossing(phase):room?w.target:prisonPos;
            float scale=onGlass?Mathf.Min(.26f,width*.46f):room?.38f:1.47f;
            if(approach&&!room){
                float f=Mathf.SmoothStep(0,1,w.elapsed/.55f);
                pos=Vector3.Lerp(prisonPos,pos,f);scale=Mathf.Lerp(1.47f,scale,f);
            }
            if(onGlass && phase>.76f){float f=Mathf.InverseLerp(.76f,1,phase);pos=Vector3.Lerp(pos,w.target,f);scale=Mathf.Lerp(scale,.38f,f);}
            a.root.localPosition=pos;a.root.localScale=Vector3.one*scale;
            Vector3 face=w.eye-pos;face.y=0;
            a.root.localRotation=room&&!cross&&face.sqrMagnitude>.001f?Quaternion.LookRotation(-face):Quaternion.identity;
            if(i==2&&room&&!cross){
                float roll=cue==Cue.Trail?180:cue==Cue.Drop?Mathf.Lerp(180,0,Mathf.SmoothStep(0,1,(w.elapsed-.78f)/.57f)):0;
                a.root.localRotation*=Quaternion.Euler(0,0,roll);
            }
            Vector3 gazePoint=inspection?pos+new Vector3(w.eye.x*2.4f,w.eye.y*2+.37f,w.eye.z):w.eye;
            a.Pose(w.elapsed,onGlass?Mathf.Sin(phase*Mathf.PI):0,gate.frame.TransformPoint(gazePoint));
            a.Mark(w.glyph%10,w.lean,w.observed);
        }
        bool effects=room||onGlass||cue==Cue.Fracture;
        cracks.gameObject.SetActive(effects&&w.cracked);
        cracks.localPosition=new Vector3(.026f,-.005f,-.001f);
        cracks.localScale=Vector3.one*(w.scar?1.6f:.66f)*w.intensity;
        stain.gameObject.SetActive(w.scar&&effects);stain.localPosition=cracks.localPosition;
        drip.gameObject.SetActive(w.scar&&effects);drip.localScale=new Vector3(1,gate.size.y/.315f,1);
        deskMark.gameObject.SetActive(room&&w.scar);
        trace.gameObject.SetActive(room&&(cue==Cue.Trail || (resident&&i==0&&w.glyph%10<3)));
        trace.localPosition=w.target+Vector3.up*.13f;
        sound.transform.localPosition=cross?gate.Crossing(phase):w.target;
        bool roomSound=resident||onGlass||cue==Cue.Drop||cue==Cue.Edge||cue==Cue.Fracture;
        bool audible=simulatedSide || roomSound==room;
        sound.volume=audible&&!w.paused?w.volume:0;
        if((lastCue!=w.cue||i!=lastEntity||lastGlyph!=w.glyph)&&w.elapsed<1 && audible){
            if(cue==Cue.Exit||cue==Cue.Drop||cue==Cue.Fracture)sound.PlayOneShot(impact);
            if(cue==Cue.Trail||cue==Cue.Edge||i==0&&resident)sound.PlayOneShot(scrape);
        }
        lastCue=w.cue;lastEntity=i;lastGlyph=w.glyph;
    }
    public void Desk(Vector3 p){deskMark.localPosition=p;}
}
}
