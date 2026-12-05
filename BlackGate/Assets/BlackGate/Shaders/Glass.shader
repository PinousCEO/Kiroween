// The last thing drawn into every PC frame: the site (rendered by UI Toolkit into a texture) laid over the
// cell, then what has happened to the panel itself. The damage is modelled on photographs of real broken LCDs,
// not on cracked window glass: a hairline fracture running across the panel, liquid crystal leaking out along
// it as black ink with a pearly thin-film rim, bands of dead and stuck pixel columns, and a washed-out region
// where only the backlight is left. The ink keeps spreading after the blow, as it does on a real panel.
Shader "BlackGate/Glass"
{
    Properties
    {
        _UiTex("Site", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+400" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Name "Glass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_UiTex); SAMPLER(sampler_UiTex);
            CBUFFER_START(UnityPerMaterial)
                float _BrittleGlass;
                float _PressureResponse;
                float4 _UiTex_ST;
                float4 _Pane;          // xy: size of the picture in metres, z: site opacity, w: time
                float4 _ImpactA;       // xy metres from the centre, z level 0..1, w age in seconds
                float4 _ImpactB;
                float4 _Fx;            // x glitch, y scanline, z flash, w blood
                float4 _Smear;         // xy start, zw end of the dragged hand, metres
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                o.positionCS = float4(input.positionOS.xy * 2.0, UNITY_NEAR_CLIP_VALUE, 1.0);
                return o;
            }

            float Hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float Hash21(float2 p) { p = frac(p * float2(123.34, 456.21)); p += dot(p, p + 45.32); return frac(p.x * p.y); }
            float Noise(float2 p)
            {
                float2 i = floor(p), f = frac(p); f = f * f * (3 - 2 * f);
                return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.1 + 7.3) * 0.3 + Noise(p * 4.3 + 1.9) * 0.15; }
            float SMin(float a, float b, float k) { float h = saturate(0.5 + 0.5 * (b - a) / k); return lerp(b, a, h) - k * h * (1.0 - h); }

            // The path of the fracture through an impact: a nearly straight line with a slow bow and a few kinks.
            // Returns the signed distance across the fracture (x) and the distance along it (y), in metres.
            float2 FractureFrame(float2 m, float2 hit, float2 dir, float seed)
            {
                float2 d = m - hit;
                float along = dot(d, dir);
                float2 perp = float2(-dir.y, dir.x);
                float bow = sin(along * 9.0 + seed) * 0.006 + (Noise(float2(along * 55.0, seed)) - 0.5) * 0.007 + (Noise(float2(along * 260.0, seed + 3.0)) - 0.5) * 0.0012;
                return float2(dot(d, perp) - bow, along);
            }

            // Leaked liquid crystal: a signed distance to a string of pools along the fracture that merge like
            // drops of ink, with runs that creep downward. Negative inside. The pools grow with age.
            float Ink(float2 m, float2 hit, float2 dir, float level, float age, float seed)
            {
                float grow = level * (0.55 + 0.45 * saturate(age / 26.0));
                float2 perp = float2(-dir.y, dir.x);
                // the edge of real ink is smooth but never round
                float2 q = m + (float2(Noise(m * 26.0 + seed), Noise(m * 26.0 + seed + 9.7)) - 0.5) * 0.02 * level
                             + (float2(Noise(m * 90.0 + seed), Noise(m * 90.0 + seed + 4.1)) - 0.5) * 0.004;
                float R = 0.04 * grow;
                float2 lq = float2(dot(q - hit, dir), dot(q - hit, perp));        // along and across the fracture
                float d = length(lq * float2(0.5, 1.0)) - R * 0.72;
                // small damage is one bead of ink; only a real blow strings pools along the fracture
                float chain = smoothstep(0.3, 0.6, level);
                for (int k = 0; k < 6; k++)
                {
                    float h = Hash11(k * 3.7 + seed), h2 = Hash11(k * 9.1 + seed + 2.0);
                    float side = (k % 2 == 0) ? 1.0 : -1.0;
                    float reach = (0.035 + 0.045 * k * (0.6 + 0.8 * h)) * (0.5 + level);
                    float2 c = float2(side * reach * 1.25, (h2 - 0.5) * 0.008 + sin(side * reach * 9.0 + seed) * 0.004);
                    float r = R * (0.1 + 0.3 * h2) * saturate((age - k * 1.3) / 5.0 + 0.3) * chain - (1.0 - chain) * 0.01;
                    d = SMin(d, length((lq - c) * float2(1.0 / (2.2 + 2.6 * h), 1.0)) - r, 0.007 * level + 0.001);
                }
                // runs: gravity pulls it down the panel
                for (int j = 0; j < 4; j++)
                {
                    float h = Hash11(j * 5.3 + seed + 1.0);
                    float2 top = hit + float2((h - 0.5) * R * 1.5, -R * 0.55);
                    float len = saturate((age - 3.0 - h * 7.0) / 22.0) * (0.03 + 0.07 * h) * level;
                    float2 pq = q - top; pq.y = pq.y + clamp(-pq.y, 0.0, len);
                    float w = (0.0035 + 0.003 * h) * level * chain - (1.0 - chain) * 0.01;
                    d = SMin(d, length(pq) - w, 0.006);
                }
                // the boundary follows the cell structure: ragged at the scale of a few pixels, never a clean curve
                d += (Noise(m * 420.0 + seed) - 0.5) * 0.0026 + (Noise(m * 1300.0 + seed * 3.0) - 0.5) * 0.0012;
                return d;
            }

            // Blood on the inside of the glass: where the palm struck, the smear of the hand dragged down, and runs.
            float Blood(float2 m, float age, float2 hit)
            {
                float2 a = _Smear.xy, b = _Smear.zw;
                float n = Noise(m * 90.0) * 0.6 + Noise(m * 260.0) * 0.4;
                float palm = 1.0 - smoothstep(0.03, 0.055 + n * 0.03, length((m - a) * float2(1.0, 0.8)));
                float2 ab = b - a; float t = saturate(dot(m - a, ab) / dot(ab, ab));
                float drawn = saturate((age - 0.4) / 0.9);
                float along = step(t, drawn);
                float streak = (1.0 - smoothstep(0.012, 0.034, length(m - (a + ab * t)) + (n - 0.5) * 0.02)) * along * (0.45 + 0.55 * Noise(float2(t * 40.0, m.x * 300.0)));
                float runs = 0.0;
                for (int i = 0; i < 6; i++)
                {
                    float x = b.x + (Hash11(i * 3.1 + 2.0) - 0.5) * 0.11;
                    float top = b.y + 0.03 - Hash11(i * 5.7) * 0.03;
                    float len = saturate((age - 1.4 - Hash11(i * 1.9) * 1.5) * 0.045) * (0.6 + Hash11(i * 7.7)) * 2.6;
                    float wob = (Noise(float2(m.y * 60.0, i * 9.0)) - 0.5) * 0.004;
                    float w = 0.0022 + 0.0018 * Hash11(i * 4.4);
                    float inRun = step(m.y, top) * step(top - len * 0.16, m.y);
                    float bead = 1.0 - smoothstep(w * 1.6, w * 2.6, length(m - float2(x + wob, top - len * 0.16)));
                    runs = max(runs, max((1.0 - smoothstep(w, w * 1.8, abs(m.x - x - wob))) * inRun, bead * step(0.001, len)));
                }
                float spatter = step(0.93, Noise(m * 55.0 + 4.0)) * (1.0 - smoothstep(0.05, 0.2, length(m - a)));
                return saturate(max(max(palm * (0.55 + 0.45 * n), streak), max(runs, spatter)));
            }

            // Local spider fracture at the brow contact. The room-side slivers lift off
            // this exact point while the hairline facets remain on the actual screen.
            void BrittleImpact(inout half3 rgb,inout half alpha,float2 offset,float level,float age)
            {
                if(level<=.001)return;
                float dist=length(offset);
                if(dist>.151)return;
                float angle=atan2(offset.y,offset.x+.0000001);
                float cell=(angle+3.141593)*1.4323945; // nine main fissures
                float edge=round(cell);
                float seed=frac(edge/9)*9;
                float outer=.047+.089*Hash11(seed+5);
                float bend=.12*sin(dist*111+seed)+.18*(Hash11(seed*13)-.5);
                float arcDist=(cell-edge+bend)*dist*.69813;
                float px=max(_Pane.x/_ScaledScreenParams.x,.00010);
                float spread=min(outer,.006+max(0,age)*2.5);
                float fade=(1-smoothstep(spread*.67,spread,dist))*saturate(level*2.3);
                float fork=abs(arcDist+.27*(dist-.038)) + max(0,.031-dist);
                float gap=lerp(.016,.029,Hash11(floor(cell)+14));
                float arc=(frac(dist/gap+.24*cos(angle*9)+.15*sin(angle*4))-.5)*gap;
                float ring=abs(arc)+max(0,dist-.046)*.24;
                float width=min(min(abs(arcDist),fork),ring+px*.40);
                float etch=(1-smoothstep(px*.45,px*1.7,width))*fade;
                float glint=(1-smoothstep(px*.30,px*1.25,abs(arcDist-px*1.4)))*fade;
                float a=saturate(etch*.64+glint*.45);
                rgb=rgb*(1-a)+half3(.035,.052,.067)*etch*.64+half3(.56,.70,.74)*glint*.45;
                alpha=alpha+(1-alpha)*a;
            }

            // A substrate fault described by successive changes in slope. Units are millimetres.
            // Reflected light catches just one lip of the split. The tip stays sub-pixel thin.
            void Fault(inout float2 edges, float2 p, float2 origin, float2 axis, float3 knots,
                       float3 offsets, float release, float age, float px, float weight)
            {
                float2 d = p - origin;
                float s = dot(d, axis);
                float tip = min(knots.z, (age - release) * 1900.0);
                if (s < -px || s > tip + px || age < release) return;
                float2 normal = float2(-axis.y, axis.x);
                float3 progress = saturate((s - float3(0, knots.xy)) / (knots - float3(0, knots.xy)));
                float path = dot(progress, offsets - float3(0, offsets.xy));
                float across = dot(d, normal) - path;
                if (abs(across) > 2.0 + 3.0 * px) return;

                // Changes in grain cause small variations along each cut, fixed on the panel.
                float grain = Noise(float2(s * .19, axis.x * 21.0));
                across += (grain - .5) * .55 * saturate(s / 4.0);
                float taper = 1.0 - saturate(s / knots.z);
                float width = .10 + .28 * taper * weight;
                float aa = max(.09, .65 * px);
                float cap = smoothstep(-px, px, tip - s) * smoothstep(-px, px, s);
                float coverage = cap * weight * (.22 + .78 * sqrt(taper));
                float core = 1.0 - smoothstep(width - aa, width + aa, abs(across));
                float side = normal.y < 0.0 ? -1.0 : 1.0;
                float lip = 1.0 - smoothstep(-aa, .18 + aa, abs(across - side * (width + .55 * px)));
                edges = max(edges, coverage * float2(core, lip * (.36 + .64 * grain)));
            }

            void Coat(inout half3 rgb, inout half alpha, half3 colour, float opacity)
            {
                rgb = lerp(rgb, colour, opacity);
                alpha += (1.0 - alpha) * opacity;
            }

            float DriverTrace(float2 p, float x, float top, float bottom, float px)
            {
                float column = 1.0 - smoothstep(.10 * px, px, abs(p.x - x));
                return column * smoothstep(bottom - px, bottom, p.y) * (1.0 - smoothstep(top, top + px, p.y));
            }

            void LaminatedPanel(inout half3 rgb, inout half alpha, float2 offset, float level, float age)
            {
                if (level <= .001 || age < 0.0) return;
                float2 p = offset * 1000.0;
                if (any(abs(p) > float2(146.0, 98.0))) return;
                float2 pixelPitch = _Pane.xy * 1000.0 / _ScaledScreenParams.xy;
                float px = max(.10, max(pixelPitch.x, pixelPitch.y));
                float2 ne = normalize(float2(.88, .48)), sw = normalize(float2(-.74, -.67));
                float2 edges = 0;
                // The first two splits share the force axis. Later, shorter splits peel away
                // at specific bends of those faults, never crossing a parent crack.
                Fault(edges, p, 0, ne, float3(24, 64, 139), float3(3, -6, 7), -.0015, age, px, 1.0);
                Fault(edges, p, 0, sw, float3(17, 48, 103), float3(3, 0, -12), 0, age, px, .96);
                Fault(edges, p, 0, normalize(float2(-.98,.17)), float3(13,37,71), float3(-2,4,3), .005, age, px, .76);
                Fault(edges, p, 0, normalize(float2(.22,-.98)), float3(8,24,43), float3(1.8,-.6,4), .012, age, px, .70);
                Fault(edges, p, ne * 24 + float2(-ne.y,ne.x) * 3, normalize(float2(.34,.94)),
                      float3(10,25,46), float3(1.6,-.4,5), .015, age, px, .71);
                Fault(edges, p, sw * 48, normalize(float2(-.97,-.24)),
                      float3(10,24,46), float3(.8,-1.5,4), .028, age, px, .65);
                Coat(rgb, alpha, half3(.011,.014,.018), edges.x * .85 * level);
                Coat(rgb, alpha, half3(.62,.70,.72), edges.y * .68 * level);

                if (any(abs(p) > 30.0)) return;
                float settle = smoothstep(0.0, .34, age);
                // A little backlight shows through the crushed polarizer as pressure is applied.
                float2 q = float2(p.x + .48 * p.y, p.y - .26 * p.x);
                float bruise = dot(q / float2(16,9), q / float2(16,9));
                Coat(rgb, alpha, half3(.35,.39,.44), saturate(1.0 - bruise) * level * .22
                     * _PressureResponse * exp(-max(age,0.0) * 19.0));
                // A few failed address lines end in the neighbouring cells. Their length and
                // luminance settle with the ink. No drive line runs across unaffected pixels.
                float trace = DriverTrace(p, -3.2, 1.5, -23.5, px);
                trace = max(trace, DriverTrace(p, 1.4, 9.0, -11.0, px) * .77);
                trace = max(trace, DriverTrace(p, -2.0, -5.2, -14.3, px) * .48);
                Coat(rgb, alpha, half3(.016,.036,.043), trace * level * .60 * smoothstep(.018,.068,age));
                // Liquid crystal pools along the loaded diagonal; the crushed edge follows
                // individual cells, with a very thin, desaturated interference fringe.
                float2 leak = q - float2(-1.4,-.5);
                float extent = lerp(1.15, 3.65, settle);
                float edge = length(leak * float2(.50, 1.42)) - extent;
                edge = min(edge, length((leak - float2(-4.8,-1.25) * settle) * float2(.86,1.35))
                                 - extent * .72);
                float grain = Noise(floor(p / px) * px * .76);
                edge += (grain - .5) * min(extent,1.28);
                float fringe = 1.0 - smoothstep(.0, .66 + .25 * px, abs(edge - .27));
                float rimLight = smoothstep(-1.0, 2.0, leak.y) * smoothstep(.22, .66, Noise(p * .42 + 7.7));
                Coat(rgb, alpha, lerp(half3(.16,.185,.24), half3(.26,.225,.235), grain),
                     fringe * level * (.085 + .37 * rimLight));
                // A thin wick carries ink into the first sloping split; it tapers into its tip.
                float along = dot(p, ne), across = dot(p, float2(-ne.y, ne.x));
                float reach = lerp(2.0, 15.0, settle);
                float breadth = lerp(.15, 1.15, saturate(1.0 - along / reach));
                float wick = max(abs(across - .125 * along) - breadth, max(-along, along - reach));
                edge = min(edge, wick);
                float ink = 1.0 - smoothstep(-px * .6, px * .6, edge);
                Coat(rgb, alpha, half3(.003,.004,.006), ink * level * .97);
            }

            // Everything one impact does to the panel, composited over rgb/alpha.
            void Damage(inout half3 rgb, inout half alpha, float2 m, float2 uv, float2 hit, float2 dir, float level, float age, float seed, float time)
            {
                if (level <= 0.001) return;
                float px = _Pane.x / _ScaledScreenParams.x;                    // one pixel in metres
                float2 f = FractureFrame(m, hit, dir, seed);
                float span = (0.05 + 0.85 * level * level) * saturate(0.25 + age * 6.0);     // the fracture runs out from the blow
                float onLine = step(abs(f.y), span);
                float ink = Ink(m, hit, dir, level, age, seed);

                // --- the side of the panel that lost its drive lines: only the backlight is left
                float below = smoothstep(0.0, 0.004, -f.x);
                float wash = below * level * level * (1.0 - smoothstep(0.004, 0.07, -f.x)) * onLine * 0.3;
                half3 pale = half3(0.62, 0.74, 0.86) * (0.55 + 0.25 * Fbm(m * 9.0 + seed));
                rgb = lerp(rgb, pale, wash * 0.5); alpha = alpha + (1 - alpha) * wash * 0.5;

                // --- columns: stuck on in a primary colour, or dead. Dense near the blow, sparse further out.
                float column = floor(uv.x * _ScaledScreenParams.x);
                float bandCentre = (hit.x - 0.11 * level) / _Pane.x + 0.5;
                float inBand = 1.0 - smoothstep(0.03 * level, 0.085 * level, abs(uv.x - bandCentre));
                float group = floor(column / (1.0 + floor(Hash11(floor(column / 9.0) + seed) * 5.0)));
                float pick = Hash11(group * 1.37 + seed * 5.0);
                float stuck = step(1.0 - (0.022 + 0.6 * inBand) * level, Hash11(group * 7.13 + seed));
                // each column starts at the fracture and runs to the lower edge, some of them broken on the way
                float run = step(f.x, 0.002 + (Hash11(group * 2.9 + seed) - 0.5) * 0.02) * onLine;
                float gap = step(0.22, Noise(float2(group * 13.0, uv.y * (3.0 + 30.0 * Hash11(group + 3.0)))));
                half3 hue = pick < 0.16 ? half3(0.02, 0.95, 1.0) : pick < 0.32 ? half3(1.0, 0.05, 0.9) : pick < 0.46 ? half3(0.1, 1.0, 0.15) : pick < 0.58 ? half3(1.0, 0.12, 0.08)
                          : pick < 0.68 ? half3(0.1, 0.2, 1.0) : pick < 0.8 ? half3(0.95, 0.97, 1.0) : half3(0.0, 0.0, 0.0);
                float k = stuck * run * gap * (0.82 + 0.18 * step(0.1, Hash11(floor(time * 11.0) + group)));
                rgb = lerp(rgb, hue * 0.85, k); alpha = alpha + (1 - alpha) * k;

                // --- the fracture itself: a hairline, lit on one edge
                float fade = onLine * saturate((span - abs(f.y)) / 0.02);
                float hair = (1.0 - smoothstep(px * 0.5, px * 1.4, abs(f.x))) * fade;
                float lit = (1.0 - smoothstep(px * 0.5, px * 1.5, abs(f.x - px * 1.6))) * fade;
                rgb = lerp(rgb, half3(0.01, 0.012, 0.014), hair * 0.9); alpha = alpha + (1 - alpha) * hair * 0.9;
                rgb += half3(0.7, 0.85, 0.9) * lit * 0.55 * (0.5 + 0.5 * Noise(float2(f.y * 700.0, seed))); alpha = saturate(alpha + lit * 0.5);

                // --- ink: opaque, and around it the thin film that makes the pearly rim on real panels
                float outside = step(0.0, ink);
                // backlight leaks out of the wound: a soft pale bleed, stronger on the dead side, in uneven patches
                float blot = smoothstep(0.25, 0.75, Fbm(m * 23.0 + seed * 2.0));
                float bleed = exp(-ink / (0.004 + 0.012 * level)) * outside * (0.16 + 0.5 * blot) * saturate(level * 1.6) * (0.55 + 0.45 * below);
                half3 bleedHue = lerp(half3(0.55, 0.62, 0.95), half3(0.9, 0.95, 1.0), exp(-ink / 0.004));
                rgb = lerp(rgb, bleedHue, bleed); alpha = alpha + (1 - alpha) * bleed;
                // thin-film colours where the leak is still spreading, only in places and only a pixel or two wide
                float film = (1.0 - saturate(ink / (px * 2.2))) * outside * (0.35 + 0.65 * blot);
                half3 pearl = 0.55 + 0.45 * cos(6.2831853 * (ink / (px * 3.0) + Noise(m * 60.0) * 2.0 + half3(0.0, 0.33, 0.67)) + seed);
                pearl = lerp(pearl, half3(0.92, 0.96, 1.0), 0.5);
                rgb = lerp(rgb, pearl, film * 0.7); alpha = alpha + (1 - alpha) * film * 0.7;
                float body = 1.0 - smoothstep(-px, px, ink);
                rgb = lerp(rgb, half3(0.004, 0.004, 0.006), body); alpha = alpha + (1 - alpha) * body;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 m = (uv - 0.5) * _Pane.xy;
                float time = _Pane.w;

                // the site: horizontal tearing, colour separation and a scanline when the system is under stress
                float glitch = _Fx.x;
                float band = floor(uv.y * 38.0 + time * 9.0);
                float tear = (Hash11(band + floor(time * 13.0) * 17.0) - 0.5) * step(0.86, Hash11(band * 1.7 + floor(time * 7.0))) * glitch * 0.09;
                float2 uiUV = uv + float2(tear, 0);
                float split = glitch * 0.005;
                half4 ui = SAMPLE_TEXTURE2D(_UiTex, sampler_UiTex, uiUV);
                half4 uiR = SAMPLE_TEXTURE2D(_UiTex, sampler_UiTex, uiUV + float2(split, 0));
                half4 uiB = SAMPLE_TEXTURE2D(_UiTex, sampler_UiTex, uiUV - float2(split, 0));
                ui = half4(uiR.r, ui.g, uiB.b, max(ui.a, max(uiR.a, uiB.a) * 0.6));
                float scan = 0.5 + 0.5 * sin(uv.y * _ScaledScreenParams.y * 1.57);
                ui.rgb *= 1.0 - _Fx.y * 0.12 * scan;
                ui.rgb *= 1.0 + (Hash21(uv * _ScaledScreenParams.xy + time) - 0.5) * 0.06 * (_Fx.y + glitch * 3.0);
                ui *= _Pane.z;

                half3 rgb = 0; half alpha = 0;
                float blood = _Fx.w > 0.001 ? Blood(m, _ImpactB.w, _ImpactB.xy) * _Fx.w : 0.0;
                half3 bloodColour = half3(0.105, 0.004, 0.006) * (0.5 + 0.7 * Noise(m * 420.0));
                rgb = bloodColour * blood * 0.94; alpha = blood * 0.94;
                rgb = rgb * (1 - ui.a) + ui.rgb; alpha = alpha + (1 - alpha) * ui.a;

                if(_BrittleGlass>1.5)
                    LaminatedPanel(rgb,alpha,m-_ImpactB.xy,_ImpactB.z,_ImpactB.w);
                else if(_BrittleGlass>.5)
                    BrittleImpact(rgb,alpha,m-_ImpactB.xy,_ImpactB.z,_ImpactB.w);
                else
                {
                    Damage(rgb, alpha, m, uv, _ImpactA.xy, normalize(float2(0.93, -0.36)), _ImpactA.z, _ImpactA.w, 1.7, time);
                    Damage(rgb, alpha, m, uv, _ImpactB.xy, normalize(float2(0.82, 0.57)), _ImpactB.z, _ImpactB.w, 6.3, time);
                }

                if (_BrittleGlass>1.5 && _ImpactA.w>0)
                {
                    float edge=smoothstep(.30,1.02,length((uv-.5)*2));
                    half hit=_ImpactA.w*(.10+.79*edge);
                    rgb=lerp(rgb,half3(.82,.012,.041),hit);
                    alpha=alpha+(1-alpha)*hit;
                }

                // white-out at the moment of impact
                float flash = _Fx.z;
                rgb += half3(0.9, 0.95, 1.0) * flash; alpha = saturate(alpha + flash);
                return half4(rgb, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
