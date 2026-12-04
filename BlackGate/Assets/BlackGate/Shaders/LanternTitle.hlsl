#ifndef BLACKGATE_LANTERN_TITLE_INCLUDED
#define BLACKGATE_LANTERN_TITLE_INCLUDED

// The illustrator's registration frame, measured in pixels from its upper left.
// All five plates share one linear-clamp sampler. Sampling is done in linear colour.
static const float2 TitleSize = float2(1672,941);
static const float4 LanternCrop = float4(205,154,625,814);
static const float4 LetteringCrop = float4(884,158,1454,620);
static const float4 MascotCrop = float4(1075,65,1295,191);
static const float4 PlaqueCrop = float4(872,620,1488,789);

float2 TitleUV(float2 p, float4 crop)
{
    float2 uv=(p-crop.xy)/(crop.zw-crop.xy);
    return float2(uv.x,1-uv.y);
}
float InsidePlate(float2 uv)
{
    return all(uv>=0) && all(uv<=1) ? 1.0 : 0.0;
}
float2 TitleRotate(float2 p, float angle)
{
    float sine,cosine;
    sincos(angle,sine,cosine);
    return float2(cosine*p.x-sine*p.y,sine*p.x+cosine*p.y);
}
float TitleHash(float2 p)
{
    float3 q=frac(float3(p.xyx)*float3(.1031,.1030,.0973));
    q+=dot(q,q.yzx+33.33);
    return frac((q.x+q.y)*q.z);
}
float SoftPool(float2 d,float2 radii)
{
    d/=radii;
    return exp2(-dot(d,d)*2.15);
}
float FourPoint(float2 d,float span)
{
    float2 a=abs(d);
    return exp2(-a.x*.12-a.y*.12)*exp2(-min(a.x,a.y)*.85)
           *saturate(1-max(a.x,a.y)/span);
}

// One candidate per cell. Their paths drift across the courtyard at different speeds.
// The large soft circles are deliberately rare, so the title stays legible.
float3 LanternDust(float2 p,float t,float field,float speed)
{
    float2 drift=p+float2(-10*t,speed*t);
    drift.x+=14*sin(drift.y*.006+t*.53+field*.4);
    float2 tile=floor(drift/field), f=frac(drift/field);
    float seed=TitleHash(tile+field);
    float2 anchor=.16+.68*float2(TitleHash(tile+.775),TitleHash(tile+13.4));
    float2 d=(f-anchor)*field;
    d.x+=4.1*sin(t*1.62+seed*28);
    float r=lerp(1.55,3.2,seed);
    float dotCore=exp2(-dot(d,d)/(r*r));
    float halo=exp2(-dot(d,d)/(r*r*9));
    float lit=saturate(.46+.54*sin(t*(.9+seed)+seed*49));
    float power=lit*lit*smoothstep(.18,.77,seed);
    return lerp(float3(.34,.67,.98),float3(1,.50,.14),smoothstep(.26,.58,seed))*
        (dotCore*.98+halo*.065)*power;
}

float3 HouseWisp(float3 glass,float2 p,float t,float awake,float hover,float kick)
{
    // Upper pane to fire bowl, inside the iron ribs. The curls are in the
    // glass; the pearly silhouette and its two eyes move independently.
    if(any(p<float2(371,392)) || any(p>float2(516,609))) return glass;
    float2 c=float2(428+6*sin(t*1.23)+2.8*sin(t*2.3)+hover*4,
                    530+8*sin(t*1.58)-3*cos(t*.76)-kick*12);
    float2 d=p-c;
    float pane=smoothstep(0,11,min(min(p.x-371,516-p.x),min(p.y-392,609-p.y)));
    float plume=saturate(-d.y/125);
    float bend=sin(plume*6.8-t*1.75)*16*plume+8*plume;
    float trail=exp2(-abs(d.x-bend)*lerp(.07,.48,plume))*plume*(1-plume);
    float trailEdge=exp2(-abs(d.x-bend-8*sin(plume*5+t*1.4))*.55)*plume*(1-plume);
    glass+=pane*awake*(float3(.14,.53,.88)*trail+float3(.28,.79,1.05)*trailEdge
        +float3(.10,.37,.59)*SoftPool(d,float2(59,66)));

    float2 q=TitleRotate(d,-.071*sin(t*1.27)-.035*hover)/float2(42,47);
    float skirt=smoothstep(-.18,.85,q.y);
    q.x-=skirt*(.135*sin(t*1.65+q.y*2.1)-.105);
    float width=.88+.09*skirt-.13*smoothstep(.18,.91,q.y);
    float crown=length(float2(q.x/.88,(q.y+.20)/.85))-1;
    float side=q.y<-.20 ? crown*.88 : abs(q.x)-width;
    float drape=q.x*9.1+1.2*q.y+.60*sin(t*1.5+q.y*2.3);
    float hem=q.y-(.65+.16*cos(drape)+.10*q.x);
    float softness=.14;
    float outline=max(side,hem)+pow(max(softness-abs(side-hem),0),2)/(4*softness);
    float ink=(1-smoothstep(-.018,.018,outline))*awake*pane;
    float nx=clamp(q.x/width,-1,1), ny=clamp((q.y+.20)/.85,-1,1);
    float z=sqrt(saturate(1-nx*nx-min(0,ny)*min(0,ny)));
    float fold=(.5+.5*cos(drape))*skirt;
    float3 n=normalize(float3(nx+skirt*.46*sin(drape),min(0,ny)+fold*.38,max(.08,z)));
    float moon=saturate(dot(n,normalize(float3(-.72,-.55,.32))));
    float amber=saturate(dot(n,normalize(float3(.65,.70,-.08))));
    float fres=pow(1-saturate(n.z),1.8);
    float3 cloth=lerp(float3(.085,.17,.30),float3(.40,.66,.82),moon);
    cloth+=float3(.51,.24,.063)*amber+float3(.40,.58,.67)*fres;
    // Lower folds transmit the warm light from the bowl. As the hem thins,
    // the scratches and specular highlights on the glass show through it.
    cloth+=float3(.45,.26,.09)*skirt*skirt*(.40+.60*fold);
    cloth+=float3(.18,.28,.35)*SoftPool(q-float2(-.25,-.56),float2(.42,.48));
    float contour=exp2(-abs(outline)*36);
    cloth+=contour*lerp(float3(.47,.83,.96),float3(.90,.60,.24),saturate(.45+.42*q.x+.31*q.y));
    float density=clamp(.29+.51*z-.23*skirt+fold*.16+contour*.22,.18,.92);
    float3 transmitted=glass*(.70+.18*z)+.26*glass*glass;
    float3 spirit=lerp(transmitted,cloth,density);
    float blink=1-smoothstep(0,.105,abs(frac((t+1.4)/4.8)*4.8-2.4));
    float2 gaze=float2(.027*sin(t*.76)+.035*hover,-.018*cos(t*.88));
    float2 eyes=q-gaze-float2(0,-.15);
    eyes.x=abs(eyes.x)-.275;
    float eye=length(eyes/float2(.084,lerp(.141,.021,blink)));
    spirit=lerp(spirit,float3(.017,.024,.046),.92*(1-smoothstep(.85,1.10,eye)));
    return lerp(glass,spirit,ink);
}

float3 TitleComet(float2 p,float phase,float strength)
{
    if(strength<=.001) return 0;
    // A little gold/blue ember arcs from the chamber to the punctuation star.
    float u=saturate((p.x-428)/749);
    float y=525+55*u-151*sin(u*3.14159);
    float dy=p.y-y, along=(phase-u)*749;
    float tail=exp2(-abs(dy)*.22)*exp2(-max(0,along)*.026)
               *smoothstep(-2,4,along)*smoothstep(.01,.08,u)*smoothstep(.005,.06,1-u);
    float2 head=p-float2(428+749*phase,525+55*phase-151*sin(phase*3.14159));
    return strength*(tail*float3(.14,.40,.72)+
        FourPoint(head,16)*float3(.84,.70,.42)+SoftPool(head,float2(8,8))*float3(.75,.57,.25));
}

// Strands of different colours cross in depth behind the leading ember.
// Their lit edges and the small sparks use the same curved path as the nucleus.
float2 SignaturePoint(float u)
{
    return float2(429+747*u,525+57*u-151*sin(u*3.14159));
}
float3 CrossingRibbon(float2 p,float progress,float t)
{
    float3 light=0;
    if(progress<0 || progress>1.60) return light;
    float phase=saturate(progress);
    float u=saturate((p.x-429)/747), lag=phase-u;
    float energy=smoothstep(0,.11,progress)*(1-smoothstep(.95,1.35,progress));
    if(energy>0 && p.x>429 && p.x<1176 && lag>=0 && lag<.292)
    {
        float tail=lag/.292, body=pow(1-tail,.70);
        float twist=tail*12.6-t*2.95;
        float spread=sin(tail*3.14159)*9.8;
        float axis=p.y-SignaturePoint(u).y;
        float depth=.5+.5*cos(twist);
        float width=body*(1.85+3.3*depth)+.45;
        float edge=axis-spread*sin(twist);
        float spin=exp2(-edge*edge/(width*width));
        float fold=abs(axis+.76*spread*sin(twist)-1.5);
        float weave=exp2(-fold*fold/(1.6+body*body*5));
        float haze=exp2(-axis*axis/(68+spread*spread));
        float3 silk=lerp(float3(.098,.35,.62),float3(.65,.55,.27),u*u);
        light+=body*energy*(silk*(spin*(.58+.33*depth)+haze*.14)
              +float3(.66,.49,.86)*weave*.50
              +float3(.36,.66,.92)*exp2(-abs(edge-width*.60)*1.40)*.34);
    }
    float2 head=p-SignaturePoint(phase);
    light+=energy*(float3(.85,.60,.26)*SoftPool(head,float2(12,9))
              +float3(1.10,.81,.45)*FourPoint(head,23));
    [unroll] for(int j=0;j<4;j++)
    {
        float particle=phase-(j+1)*.040;
        float2 debris=SignaturePoint(saturate(particle));
        debris.y+=sin(t*3.8+j*2.8)*(6.6+j*3.4);
        float2 d=p-debris;
        light+=energy*smoothstep(0,.12,particle)*(.70-.09*j)*
            lerp(float3(.46,.81,1),float3(1,.56,.25),j/3.0)*
            (SoftPool(d,float2(2.7,2.7))+FourPoint(d,6.5)*.55);
    }
    float landing=progress-1;
    if(landing>=0)
    {
        float burst=sin(saturate(landing/.60)*3.14159);
        float radius=11+48*smoothstep(0,.60,landing);
        [unroll] for(int k=0;k<5;k++)
        {
            float a=k*1.25664+.38+.17*sin(k*5.81);
            float2 offset=float2(cos(a),.73*sin(a))*radius*(.78+.18*cos(k*1.44));
            float2 d=p-(float2(1176,582)+offset);
            light+=burst*lerp(float3(.31,.66,.96),float3(.96,.60,.29),.5+.5*cos(k*1.8))*
                (FourPoint(d,11-k*.64)+.26*SoftPool(d,float2(4,4)));
        }
        light+=float3(.59,.34,.11)*(1-smoothstep(0,.24,landing))*
            SoftPool(p-float2(1176,582),float2(25,17));
    }
    return light;
}

float VioletInk(float3 rgb)
{
    float bright=max(.012,max(rgb.r,rgb.b));
    return smoothstep(.035,.17,(rgb.b-rgb.g)/bright)*
           smoothstep(-.10,.015,(rgb.b-rgb.r)/bright);
}

float3 RenderLanternTitle(float2 uv,float4 motion,float2 look)
{
    float2 p=float2(uv.x,1-uv.y)*TitleSize;
    float t=motion.x,focus=motion.y,press=motion.z;
    float kick=press<0 ? 0 : sin(3.14159*saturate(press/.63));
    // The fixed hook is part of the background. Rotate its suspended load
    // about the very same pixel after applying the distant-camera move.
    float2 parallax=float2(2.8*sin(t*.51)+look.x*7,1.7*cos(t*.43)-look.y*4);
    float2 bg=(p-TitleSize*.5)*.989+TitleSize*.5+parallax;
    float2 backUV=float2(bg.x/TitleSize.x,1-bg.y/TitleSize.y);
    float3 scene=SAMPLE_TEXTURE2D(_MainTex,sampler_MainTex,backUV).rgb;
    float kindle=lerp(.55,1,smoothstep(.05,.88,t));
    float flicker=.79+.13*sin(2.82*t+.3)+.056*sin(5.33*t)*sin(1.31*t)+focus*.22+kick*.38;
    scene*=lerp(.76,1,smoothstep(.04,1.05,t));
    // Warm bounce on the carved left pier and paving is driven by the same lamp.
    scene+=float3(.095,.037,.008)*(flicker-.58)*
        (SoftPool(bg-float2(190,593),float2(175,240))+.65*SoftPool(bg-float2(356,790),float2(235,72)));
    // Slowly drifting haze sits behind the typography and the iron lamp.
    float haze=sin(bg.x*.006+bg.y*.010-t*.42)+.5*sin(bg.x*.014-bg.y*.006+t*.25);
    scene+=float3(.014,.025,.055)*smoothstep(-1,1.4,haze)*SoftPool(bg-float2(839,409),float2(660,200));
    scene+=LanternDust(bg,t,134,17)*.65;

    float angle=.022*sin(t*1.17)+.007*sin(t*2.53+.3)+.004*look.x+kick*.023;
    float2 pivot=float2(416,161);
    float2 lamp=TitleRotate(bg-pivot,-angle)+pivot;
    float2 lampUV=TitleUV(lamp,LanternCrop);
    float4 metal=SAMPLE_TEXTURE2D(_LanternTex,sampler_MainTex,lampUV);
    metal.a*=InsidePlate(lampUV);
    float2 furnace=lamp-float2(429,529);
    float lampPool=SoftPool(furnace,float2(96,134));
    metal.rgb*=1+.16*(flicker-.78)*lampPool;
    metal.rgb+=float3(.11,.047,.009)*kindle*flicker*lampPool;
    metal.rgb=HouseWisp(metal.rgb,lamp,t,smoothstep(.07,.85,t),focus,kick);
    scene=lerp(scene,metal.rgb,metal.a);

    float entrance=smoothstep(.12,1.12,t);
    float2 letter=p+float2(0,-17*(1-entrance));
    float2 typeUV=TitleUV(letter,LetteringCrop);
    float4 gild=SAMPLE_TEXTURE2D(_LetteringTex,sampler_MainTex,typeUV);
    float2 silkPoint=letter+float2(4.5*sin(t*1.25+letter.y*.013),3.5*cos(t*1.18+letter.x*.011));
    float2 silkUV=TitleUV(silkPoint,LetteringCrop);
    float4 silk=SAMPLE_TEXTURE2D(_LetteringTex,sampler_MainTex,silkUV);
    float giltMask=saturate((gild.r-gild.b)*3.7+.12)*saturate(gild.r*2);
    float reveal=smoothstep(-.18,.09,entrance-(letter.y-LetteringCrop.y)/865);
    float sweep=fmod(t+1.4,6.7)*380-320;
    float lightBand=exp2(-abs(letter.x*.81-letter.y*.38-sweep)*.035);
    gild.a*=1-VioletInk(gild.rgb);
    silk.a*=VioletInk(silk.rgb);
    silk.rgb*=1+.32*sin(silkPoint.y*.03-t*1.46);
    scene=lerp(scene,silk.rgb,silk.a*InsidePlate(silkUV)*entrance*reveal);
    gild.rgb+=float3(.65,.38,.13)*lightBand*giltMask;
    scene=lerp(scene,gild.rgb,gild.a*InsidePlate(typeUV)*entrance*reveal);

    float arrival=smoothstep(.52,1.42,t);
    float2 mascotPivot=float2(1197,174);
    float peep=sin(2.15*t)*2.2+sin(1.32*t)*1.5;
    // Tiny mascot's hands land on the top of the lettering; it continues to
    // pivot on that ledge to watch the lantern after its entrance.
    float2 perched=TitleRotate(p-mascotPivot,-.028*sin(1.24*t)-focus*.022)+mascotPivot;
    perched.y+=22*(1-arrival)-peep*(1-smoothstep(126,177,p.y));
    float2 mascotUV=TitleUV(perched,MascotCrop);
    float4 mascot=SAMPLE_TEXTURE2D(_MascotTex,sampler_MainTex,mascotUV);
    scene=lerp(scene,mascot.rgb,mascot.a*InsidePlate(mascotUV)*arrival);

    float plaqueOn=smoothstep(.62,1.20,t);
    float2 plaqueUV=TitleUV(p,PlaqueCrop);
    float4 plaque=SAMPLE_TEXTURE2D(_PlaqueTex,sampler_MainTex,plaqueUV);
    float2 center=p-float2(1180,701);
    float metalness=saturate((plaque.r-plaque.b)*5.0)*saturate(plaque.r*3);
    float rimSpark=exp2(-abs(center.x*.87+center.y*.48-(fmod(t+2,5.8)*220-455))*.036);
    plaque.rgb*=1+focus*.18-kick*.17;
    plaque.rgb+=metalness*float3(.67,.39,.12)*(rimSpark*(.47+focus*.85)+focus*.17);
    scene=lerp(scene,plaque.rgb,plaque.a*InsidePlate(plaqueUV)*plaqueOn);
    // A wandering star catches both diamond counters, then the divider.
    float counterBeat=6.5;
    float twinkle=fmod(t+3.4,counterBeat);
    scene+=float3(.85,.55,.18)*entrance*(
        FourPoint(p-float2(1137,328),18)*exp2(-18*abs(twinkle-1.45))
        +FourPoint(p-float2(1247,326),20)*exp2(-18*abs(twinkle-1.80))
        +FourPoint(p-float2(1176,582),20)*exp2(-13*abs(twinkle-2.18)));
    float glide=frac((t+.7)/6.5)*2.35;
    if(glide<1) scene+=TitleComet(p,glide,(.55+.45*focus)*sin(glide*3.14159));
    if(press>=0) scene+=CrossingRibbon(p,press/.39,t)*1.20;
    else if(motion.w>=0) scene+=CrossingRibbon(p,motion.w/1.16,t);
    scene+=LanternDust(p+float2(512,66),t,238,30)*.66;
    return max(scene,0);
}
#endif
