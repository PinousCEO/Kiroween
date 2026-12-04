using UnityEngine;
namespace BlackGate {
public partial class BlackGateGame {
    readonly Color ink=new Color(.045f,.065f,.069f),sheet=new Color(.075f,.103f,.106f),mint=new Color(.64f,.85f,.73f),muted=new Color(.59f,.66f,.64f),amber=new Color(.94f,.69f,.37f),red=new Color(.94f,.37f,.32f);
    Vector2 pan,chatScroll;float zoom=1,H,W,M;
    GUIStyle type;Font mono;
    Texture2D falloff;
    void Lens(){
        if(!falloff){
            const int size=96;falloff=new Texture2D(size,size,TextureFormat.RGBA32,false);
            var pixels=new Color32[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){
                float u=(x+.5f)/size*2-1,v=(y+.5f)/size*2-1;
                float edge=Mathf.Clamp01((u*u+v*v-.23f)/1.60f);
                pixels[y*size+x]=new Color32(2,5,7,(byte)(edge*edge*188));
            }
            falloff.SetPixels32(pixels);falloff.Apply();falloff.wrapMode=TextureWrapMode.Clamp;
        }
        GUI.DrawTexture(new Rect(0,H*.12f,M,H*.74f),falloff);
        if(Active&&C.containmentState==Seal.Unstable){
            for(float y=H*.12f+Mathf.Repeat(Time.unscaledTime*9,7);y<H*.86f;y+=7)Fill(new Rect(0,y,M,1),new Color(.4f,.44f,.39f,.06f*intensity));
        }
    }
    void Fill(Rect r,Color c){var old=GUI.color;GUI.color=c;GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=old;}
    void Text(Rect r,string str,float size,Color color,bool bold=false){
        type.fontSize=(int)size;type.fontStyle=bold?FontStyle.Bold:FontStyle.Normal;type.normal.textColor=color;GUI.Label(r,str,type);
    }
    void Line(Vector2 a,Vector2 b,Color c,float width=1){
        var matrix=GUI.matrix;GUIUtility.RotateAroundPivot(Mathf.Atan2(b.y-a.y,b.x-a.x)*Mathf.Rad2Deg,a);
        Fill(new Rect(a.x,a.y,(b-a).magnitude,width),c);GUI.matrix=matrix;
    }
    bool Btn(Rect r,string label,bool enabled=true){
        bool hover=r.Contains(Event.current.mousePosition);
        Fill(r,enabled&&hover?new Color(.21f,.30f,.27f):sheet);
        Fill(new Rect(r.x,r.y,r.width,1),enabled?mint:muted);
        Text(new Rect(r.x+10,r.y+7,r.width-15,r.height-5),label,16,enabled?mint:muted);
        return enabled&&GUI.Button(r,GUIContent.none,GUIStyle.none);
    }
    void OnGUI(){
        if(headset||s==null)return;
        textFocus=panel&&GUI.GetNameOfFocusedControl()=="relayInput";
        if(type==null){mono=Font.CreateDynamicFontFromOSFont(new[]{"Consolas","Courier New"},18);type=new GUIStyle(GUI.skin.label){font=mono,wordWrap=true,richText=false};}
        float scale=Mathf.Min(Screen.width/1280f,Screen.height/720f);
        W=Screen.width/scale;H=Screen.height/scale;M=panel?W*.7f:W;
        GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
        bool theater=s.cue==Cue.Exit||s.cue==Cue.Return;
        if(!theater&&!simRoom){
            Fill(new Rect(0,0,W,H*.12f),ink);
            Text(new Rect(24,10,300,45),"BLACK GATE",32,mint,true);
            Text(new Rect(26,53,310,23),"SESSION  /  "+s.id,15,muted);
            Text(new Rect(325,20,W-700,58),s.page==Page.Recovery?script.reversal:script.mission,19,Color.white);
            if(Btn(new Rect(W-332,18,158,40),live?"QUEST / LAN":"PC SIMULATOR")){live=!live;simRoom=false;PlayerPrefs.SetInt("gateQuest",live?1:0);}
            if(Btn(new Rect(W-163,18,140,40),panel?"Hide relay":"Show relay"))panel=!panel;
            GUI.enabled=!paused&&!debug&&transition<=0&&!Frozen;
            switch(s.page){
                case Page.Cipher: Cipher();break;
                case Page.Network:Graph();break;
                case Page.Cell: CellUI();break;
                case Page.Recovery: Recovery();break;
                case Page.Result: Result();break;
            }
            if(panel)Chat();
            GUI.enabled=true;
            Fill(new Rect(0,H*.86f,W,H*.14f),ink);
            Text(new Rect(25,H*.86f+10,W-50,36),feedback.Length==0?"Awaiting local input.":feedback,18,amber);
            string controls=live?"Headset tracking  /  E record":"Sim head: arrows   Lean: , .   Home: centre   V: room view";
            Text(new Rect(25,H*.86f+49,W-60,46),controls+"     |     Esc pause"+(lab?"    F1 tests":""),15,muted);
        }else{
            Text(new Rect(18,16,W-36,36),theater?"PHYSICAL DISPLAY  /  BOUNDARY ACTIVE":"ROOM SIMULATION   /   V to return   /   Arrows to look   /   E to record",18,mint);
            if(simRoom&&Active&&gaze.seen)Text(new Rect(W*.4f,H*.65f,400,42),"[ E ]  RECORD",24,amber);
        }
        if(s.cue==Cue.Fracture||theater){
            float pulse=Mathf.Clamp01(1-Mathf.Abs(s.elapsed-.93f)*6)*flash;
            if(pulse>0)Fill(new Rect(0,0,W,H),new Color(.9f,.72f,.6f,pulse));
            if(s.cracked&&!simRoom){Vector2 p=new Vector2(W*.55f,H*.49f);for(int j=0;j<8;j++){float a=j*2.4f;Vector2 q=p+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*Mathf.Min(1,s.elapsed*2)*35*intensity;Line(p,q,muted);Line(q,q+(q-p)*.5f+Vector2.right*7,muted);}}
        }
        if(transition>0){
            float f=backFold?transition/.55f:1-transition/.72f;
            for(int i=0;i<9;i++){
                float a=i*2.4f;Vector2 centre=new Vector2(M*.5f,H*.48f);Vector2 p=centre+new Vector2(Mathf.Cos(a)*M*.42f,Mathf.Sin(a)*H*.33f)*(1-f);
                Line(p,centre,mint);Text(new Rect(p.x,p.y,95,34),"0x"+(i*39).ToString("X2"),16,mint);
            }
        }
        if(Frozen&&!paused&&!debug){Fill(new Rect(0,H*.73f,M,62),ink);Text(new Rect(24,H*.73f+10,M-48,52),"Waiting for calibrated Quest tracking. Threats paused. Select QUEST / LAN above to switch to PC simulation.",17,amber);}
        if(paused||debug)Overlay();
    }
    void Surface(){
        Fill(new Rect(0,H*.12f,M,H*.74f),new Color(.05f,.083f,.087f));
        for(int i=0;i<M;i+=36)Fill(new Rect(i,H*.12f,1,H*.74f),new Color(.085f,.12f,.12f));
        for(float y=H*.12f;y<H*.86f;y+=36)Fill(new Rect(0,y,M,1),new Color(.085f,.12f,.12f));
    }
    void Cipher(){
        Surface();Text(new Rect(32,H*.18f,M-64,40),"ACCESS   /   ENCRYPTED",18,amber);
        Text(new Rect(32,H*.24f,M-60,66),"Align the three relays",38,Color.white,true);
        Text(new Rect(34,H*.34f,M-65,50),"Match each rotor to its engraved reference.",19,muted);
        string[] symbols={"I","II","III","IV"};
        for(int i=0;i<3;i++){
            float x=34+i*(M-60)/3f;
            float width=(M-90)/3f;
            var ctr=new Vector2(x+width*.49f,H*.537f);
            for(int j=0;j<48;j++){
                float a=(j-12)*Mathf.PI/24;
                Vector2 axis=new Vector2(Mathf.Cos(a),Mathf.Sin(a));
                var accent=j==s.rings[i]*12?amber:muted;
                Line(ctr+axis*(j%12==0?39:46),ctr+axis*50,accent,j%12==0?2:1);
            }
            Text(new Rect(ctr.x-21,ctr.y-18,57,43),symbols[s.rings[i]],24,Color.white,true);
            if(Btn(new Rect(x,H*.641f,width,40),"REF "+symbols[script.key[i]]+"    /  Rotate"))s.rings[i]=(s.rings[i]+1)%4;
        }
        if(Btn(new Rect(34,H*.71f,220,48),"Establish link",s.cue==Cue.Still))Handshake();
    }
    void Handshake(){
            if(System.Array.TrueForAll(new[]{0,1,2},i=>s.rings[i]==script.key[i])){s.cracked=true;s.Begin(Cue.Fracture);feedback="Handshake accepted.";Save();}
            else feedback="Rotor mismatch. Match I–IV to each REF.";
    }
    Vector2 Node(int n){
        Vector2[] pos={new Vector2(.14f,.52f),new Vector2(.37f,.39f),new Vector2(.66f,.34f),new Vector2(.68f,.62f),new Vector2(.37f,.69f),new Vector2(.83f,.46f)};
        Vector2 p=pos[n];return new Vector2(M*.5f+(p.x-.5f)*M*zoom+pan.x,H*.5f+(p.y-.5f)*H*zoom+pan.y);
    }
    string NodeTitle(int n)=>n==0?"LOCAL":n==4?"REVERSE":n==5?"IMITATOR":script.cells[n-1].code;
    void Graph(){
        Surface();var e=Event.current;var area=new Rect(0,H*.18f,M,H*.59f);
        if(area.Contains(e.mousePosition)){
            if(e.type==EventType.ScrollWheel){zoom=Mathf.Clamp(zoom-e.delta.y*.045f,.65f,1.6f);e.Use();}
            if(e.type==EventType.MouseDrag&&(e.button==0||e.button==2)){pan+=e.delta;pan=Vector2.Min(Vector2.Max(pan,new Vector2(-M*.4f,-H*.22f)),new Vector2(M*.4f,H*.22f));e.Use();}
        }
        Text(new Rect(26,H*.14f,M-190,46),"Containment network",29,Color.white,true);
        if(Btn(new Rect(M-151,H*.14f,130,36),"Fit graph")){pan=Vector2.zero;zoom=1;}
        int hovered=-1;
        for(int i=0;i<6;i++)if(new Rect(Node(i).x-69,Node(i).y-25,138,50).Contains(e.mousePosition))hovered=i;
        int[] from={0,1,2,3,2};for(int k=0;k<from.Length;k++){
            int n=k+1;var a=Node(from[k]);var b=Node(n);
            bool reversed=n<=3&&s.cells[n-1].entityLocation==Place.Room;
            if(reversed)a=Node(0);
            Color color=reversed?red:hovered==n||selected+1==n?mint:muted;Line(a,b,color);
            Vector2 dot=Vector2.Lerp(reversed?b:a,reversed?a:b,Mathf.Repeat(Time.unscaledTime*.38f,1));Fill(new Rect(dot.x-3,dot.y-3,6,6),color);
        }
        for(int i=0;i<6;i++){
            var p=Node(i);var r=new Rect(p.x-69,p.y-27,138,54);
            bool available=i==0||i<=4&&s.Unlocked(i-1);
            Fill(r,selected+1==i?new Color(.17f,.26f,.23f):sheet);Fill(new Rect(r.x,r.y,3,54),available?mint:amber);
            Text(new Rect(r.x+8,r.y+3,132,23),NodeTitle(i),15,available?Color.white:muted);
            Text(new Rect(r.x+8,r.y+27,132,22),!available?"[ LOCKED ]":i==0?"SESSION":i==4?"INVERT":s.cells[i-1].displayedStatus,14,available?mint:amber);
            if(GUI.Button(r,GUIContent.none,GUIStyle.none)){selected=i-1;feedback=i==0?"Local session link.":!available?(i==5?"Reserved expansion cell.":"Verify the preceding cell first."):i==4?script.reversal:s.cells[i-1].visited?script.cells[i-1].name+" / "+s.cells[i-1].containmentState:script.cells[i-1].task;}
        }
        if(Btn(new Rect(24,H*.77f,245,46),selected==3?"Reverse connection":"Enter selected node",selected>=0&&selected<=3&&s.Unlocked(selected)))Open(selected);
    }
    void CellUI(){
        Lens();Text(new Rect(26,H*.155f,M-44,32),FileDef.code+"    /    LIVE FEED",16,mint,true);
        Text(new Rect(26,H*.196f,M-50,58),FileDef.name,34,Color.white,true);
        string hint=C.Verified?"VERIFIED   /   record stored":s.active==0?(gaze.seen&&dwell>.85f?"[ E ]  "+FileDef.glyphs[C.puzzleState]:"Observe the effigy"):s.active==1?(head.eye.x-head.seat.x<-.045f&&gaze.seen?FileDef.glyphs[0]:head.eye.x-head.seat.x>.045f&&gaze.seen?FileDef.glyphs[1]:"Lean left and right"):C.entityLocation==Place.Prison?"[ E ] Inspect the plate":"[ E ] Record contact  "+(C.puzzleState+1)+"/3";
        Fill(new Rect(22,H*.695f,3,32),amber);
        Text(new Rect(36,H*.695f,M-60,46),hint,20,amber,true);
        Text(new Rect(22,H*.78f,M-235,52),"WASD move  /  Hold RMB to look  /  E record",16,Color.white);
        if(Btn(new Rect(M-205,H*.77f,182,44),"Return to graph",C.Verified&&s.cue==Cue.Still))Network();
    }
    void Recovery(){Surface();Text(new Rect(34,H*.25f,M-60,64),"Reverse connection",38,Color.white,true);
        Text(new Rect(36,H*.40f,M-70,136),FileDef.name+"   /   "+(s.active==0?"behind the seat":s.active==1?"on the desk":"at the landing point")+"\n"+script.repair,24,mint);}
    void Result(){Surface();Text(new Rect(32,H*.25f,M-64,56),"Containment restored",38,mint,true);
        Text(new Rect(34,H*.40f,M-68,135),s.mode==0?script.ending:script.alternate,24,Color.white);
        if(Btn(new Rect(34,H*.65f,245,48),"Start new session"))Restart();}
    void Restart(){s=new Session();feedback="";transition=0;selected=0;returnAfter=false;chatScroll=pan=Vector2.zero;zoom=1;ResetCamera();Say(script.operatorName,script.mission);Save();}
    void Chat(){
        float x=M+12,w=W-M-24;Fill(new Rect(M,H*.12f,W-M,H*.74f),ink);
        Text(new Rect(x+6,H*.14f,w,35),"RELAY  /  "+s.history.Count.ToString("00"),18,mint,true);
        var area=new Rect(x,H*.21f,w,H*.43f);float total=8;
        foreach(var msg in s.history){type.fontSize=17;total+=54+type.CalcHeight(new GUIContent(msg.body),w-34);}
        chatScroll=GUI.BeginScrollView(area,chatScroll,new Rect(0,0,w-20,total));float y=4;
        foreach(var msg in s.history){
            type.fontSize=17;float ht=type.CalcHeight(new GUIContent(msg.body),w-34)+12;
            if(msg.delay<=0){if(y+ht>=chatScroll.y&&y<=chatScroll.y+area.height&&msg.typed>=msg.body.Length)msg.read=true;
                Text(new Rect(6,y,w-28,23),msg.sender+"  "+msg.stamp+"   "+(msg.read?"read":"recv"),14,msg.sender=="UNKNOWN"?red:mint);
                Text(new Rect(6,y+24,w-33,ht),msg.typed<1?"typing...":msg.body.Substring(0,Mathf.Min(msg.body.Length,(int)msg.typed)),17,Color.white);}
            y+=ht+42;
        }
        GUI.EndScrollView();
        if(Active&&s.page==Page.Cell&&s.active==1&&C.clues==3&&!C.Verified){
            Text(new Rect(x,H*.65f,w,40),FileDef.prompt,16,amber);
            for(int j=0;j<2;j++){string val=FileDef.glyphs[j]+" "+FileDef.glyphs[1-j];if(Btn(new Rect(x+j*w*.5f,H*.70f,w*.49f,38),val))Submit(val);}
        }else if(Active&&s.page==Page.Cell&&Btn(new Rect(x,H*.69f,w,40),"Ask about this record")){Say("YOU",FileDef.prompt);Say(script.operatorName,FileDef.record);}
        GUI.SetNextControlName("relayInput");answer=GUI.TextField(new Rect(x,H*.78f,w-85,36),answer,70);
        if(Btn(new Rect(x+w-80,H*.78f,80,36),"Send")&&answer.Trim().Length>0){
            if(s.active==1&&s.page==Page.Cell)Submit(answer);
            else{Say("YOU",answer);Say(script.operatorName,Active?FileDef.reply:script.mission);}
            answer="";GUI.FocusControl(null);
        }
    }
    void Overlay(){
        Fill(new Rect(0,0,W,H),new Color(.02f,.035f,.036f,.96f));float x=46,y=38;
        Text(new Rect(x,y,W-70,58),debug?"Sequence lab":"Session paused",36,mint,true);y+=65;
        Text(new Rect(x,y,W-90,38),debug?"Frame "+frameMs.ToString("F1")+" ms   |   "+(live?"LAN":"SIM")+"   tracked "+head.tracked+"   observed "+gaze.seen+"   rev "+s.version+"   "+s.cue:"Current records are saved automatically.",18,Color.white);y+=54;
        if(debug){
            for(int i=0;i<3;i++)if(Btn(new Rect(x+i*235,y,220,43),script.cells[i].name)){s.cells[i]=new CellRecord();Enter(i);s.Begin(Cue.Still);debug=false;}
            y+=60;
            Cue[] cues={Cue.Fracture,Cue.Edge,Cue.Exit,Cue.Desk,Cue.Trail,Cue.Drop,Cue.Return};
            for(int i=0;i<cues.Length;i++)if(Btn(new Rect(x+i%4*185,y+i/4*54,172,43),cues[i].ToString())){
                Cue cue=cues[i];int cell=cue==Cue.Trail||cue==Cue.Drop?2:1;Enter(cell);
                if(cue==Cue.Fracture)s.cracked=true;
                if(cue==Cue.Exit)C.entityLocation=Place.Crossing;
                if(cue==Cue.Return){s.page=Page.Recovery;s.reverseIndex=cell;C.entityLocation=Place.Returning;}
                if(cue==Cue.Drop||cue==Cue.Trail||cue==Cue.Edge||cue==Cue.Desk)C.entityLocation=Place.Room;
                s.Begin(cue);simRoom=!live&&(cue==Cue.Trail||cue==Cue.Drop||cue==Cue.Edge||cue==Cue.Desk);debug=false;
            } y+=118;
            if(Btn(new Rect(x,y,220,41),"Behind seat")){Enter(0);s.Arrive(0);simRoom=!live;debug=false;}
            if(Btn(new Rect(x+235,y,220,41),"Surface stain")){s.scar=true;s.cracked=true;debug=false;}
            if(Btn(new Rect(x+470,y,220,41),"Inject dispatch"))Say("UNKNOWN",script.unknown);
            if(Btn(new Rect(x+705,y,205,41),"Scenario "+(s.mode+1)))s.mode=1-s.mode;y+=62;
        }
        Text(new Rect(x,y,180,30),"Effects intensity",17,muted);intensity=GUI.HorizontalSlider(new Rect(x+195,y+9,275,30),intensity,.1f,1);y+=42;
        Text(new Rect(x,y,180,30),"Audio volume",17,muted);volume=GUI.HorizontalSlider(new Rect(x+195,y+9,275,30),volume,0,1);y+=42;
        Text(new Rect(x,y,180,30),"Flash strength",17,muted);flash=GUI.HorizontalSlider(new Rect(x+195,y+9,275,30),flash,0,.65f);y+=54;
        if(Btn(new Rect(x,y,200,44),"Resume")){debug=paused=false;}
    }
}
}
