p = 'BlackGate/Assets/BlackGate/Shaders/Glass.shader'
s = open(p, encoding='utf-8').read()

a = s.index('            // Spider-web fracture around an impact.')
b = s.index('            // Blood on the inside of the glass')
new = r"""            float2 Hash22(float2 p)
            {
                float3 q = frac(float3(p.xyx) * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }
            float Fbm(float2 p) { return Noise(p) * 0.55 + Noise(p * 2.1 + 7.3) * 0.3 + Noise(p * 4.3 + 1.9) * 0.15; }

            // Broken glass around an impact, built from irregular shards on a warped polar lattice so no two
            // cracks are alike. p: metres from the impact. Returns x: hairline 0..1, y: a random number per shard,
            // z: 1 inside the shattered patch, w: the crushed, frosted centre.
            float4 Fracture(float2 p, float level, float seed)
            {
                if (level <= 0.001) return 0;
                float r = length(p) + 1e-5;
                float a = atan2(p.y, p.x);
                float2 dir = p / r;
                float reach = lerp(0.014, 0.21, level);
                const float N = 11.0;
                float u = a / 6.2831853 * N + (Noise(float2(r * 34.0, seed)) - 0.5) * 0.7;
                float v = log2(r / 0.005 + 1.0) * 2.1 + (Noise(dir * 1.7 + seed) - 0.5) * 1.1;
                float2 q = float2(u, v), cell = floor(q), f = frac(q);
                float d1 = 64.0, d2 = 64.0; float2 id = 0;
                float2 metric = float2(r * 6.2831853 / N, r * 0.33);
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(i, j), c = cell + g;
                    c.x = fmod(c.x + N * 8.0, N);
                    float2 o = Hash22(c + seed * 13.1) * 0.82 + 0.09;
                    float2 dm = (g + o - f) * metric;
                    float d = dot(dm, dm);
                    if (d < d1) { d2 = d1; d1 = d; id = c; } else if (d < d2) d2 = d;
                }
                float edge = (sqrt(d2) - sqrt(d1)) * 0.5;
                float width = 0.00013 + 0.00016 * saturate(1.0 - r / reach);
                float limit = reach * (0.5 + 0.75 * Noise(dir * 1.3 + seed * 3.0));
                float inside = 1.0 - smoothstep(limit * 0.92, limit, r);
                float hair = (1.0 - smoothstep(width, width * 2.6, edge)) * inside;
                // a few long runners that escape the patch and wander toward the frame
                const float R = 7.0;
                float s = a / 6.2831853 * R + (Noise(float2(r * 16.0, seed + 5.0)) - 0.5) * 0.22 + (Noise(float2(r * 70.0, seed + 9.0)) - 0.5) * 0.03;
                float idr = floor(s);
                float span = reach * (1.3 + 2.2 * Hash11(idr + seed));
                float dr = abs(frac(s) - 0.5) * r * 6.2831853 / R;
                float runner = (1.0 - smoothstep(width * 0.7, width * 2.2, dr)) * step(r, span) * step(limit * 0.5, r) * step(0.42, Hash11(idr * 3.1 + seed)) * saturate((span - r) / (span * 0.25));
                float crush = 1.0 - smoothstep(0.0025, 0.009 * (0.4 + level), r);
                return float4(saturate(max(hair, runner)), Hash21(id + seed), inside, crush);
            }

            // What a struck LCD does: liquid crystal pools black behind the glass, with a bruised violet rim, and
            // whole columns of pixels die or stick on. hit: metres. Returns rgb to lay over the picture and a.
            float4 PanelDamage(float2 m, float2 uv, float2 hit, float level, float time)
            {
                if (level <= 0.001) return 0;
                float2 d = m - hit;
                float wob = (Fbm(m * 34.0) - 0.5) * 0.03 * level;
                float R = 0.062 * level;
                float core = length(d * float2(1.0, 0.82)) + wob;
                float sag = length((d - float2(0.012, -0.045) * level) * float2(1.25, 0.8)) + wob * 1.3;
                float pool = max(1.0 - smoothstep(R * 0.72, R, core), 1.0 - smoothstep(R * 0.5, R * 0.72, sag));
                float rim = max(1.0 - smoothstep(R, R * 1.75, core), 1.0 - smoothstep(R * 0.72, R * 1.3, sag)) - pool;
                half3 rgb = half3(0.42, 0.12, 0.62) * rim * (0.5 + 0.5 * Noise(m * 300.0));
                float alpha = saturate(pool + rim * 0.75);
                // dead and stuck columns
                float px = 1.0 / _ScaledScreenParams.x;
                for (int i = 0; i < 9; i++)
                {
                    float h = Hash11(i * 7.31 + 1.7);
                    float x = (hit.x + (h - 0.5) * 0.3 * level) / _Pane.x + 0.5;
                    float wide = (i % 4 == 0 ? 5.0 : 1.2) * px * (i < 2 ? 1.0 : level);
                    float on = step(abs(uv.x - x), wide) * step(0.25 * (i % 3), level);
                    // some run the whole height, some only from the wound to the frame
                    float extent = i % 2 == 0 ? 1.0 : step(hit.y / _Pane.y + 0.5 + (h - 0.5) * 0.1, uv.y);
                    float flicker = 0.75 + 0.25 * step(0.2, Hash11(floor(time * 9.0) + i * 3.3));
                    half3 c = i % 5 == 0 ? half3(0.05, 0.9, 0.95) : i % 5 == 1 ? half3(0.95, 0.1, 0.8) : i % 5 == 2 ? half3(0.1, 0.95, 0.25) : i % 5 == 3 ? half3(0.9, 0.9, 0.95) : half3(0.02, 0.02, 0.02);
                    float k = on * extent * flicker * (1.0 - pool);
                    rgb = lerp(rgb, c * (i % 4 == 0 ? 0.35 : 1.0), k);
                    alpha = max(alpha, k * (i % 4 == 0 ? 0.5 : 0.92));
                }
                return float4(rgb, alpha);
            }

"""
s = s[:a] + new + s[b:]

a = s.index('                float4 fa = Fracture(m - _ImpactA.xy, _ImpactA.z, 1.7);')
b = s.index('                // the site: horizontal tearing')
new = r"""                float4 fa = Fracture(m - _ImpactA.xy, _ImpactA.z, 1.7);
                float4 fb = Fracture(m - _ImpactB.xy, _ImpactB.z, 6.3);
                // a second look from slightly up-left turns each hairline into a lit edge and a shadowed one
                float2 lit = float2(-0.00022, 0.00026);
                float glint = max(Fracture(m - _ImpactA.xy + lit, _ImpactA.z, 1.7).x, Fracture(m - _ImpactB.xy + lit, _ImpactB.z, 6.3).x);
                float lines = max(fa.x, fb.x);
                float broken = max(fa.z, fb.z);
                float shardId = fa.z > fb.z ? fa.y : fb.y;
                float level = max(_ImpactA.z * fa.z, _ImpactB.z * fb.z);
                float2 shift = (Hash22(float2(shardId * 91.7, shardId * 37.3)) - 0.5) * 0.0042 * broken * (0.35 + level) / _Pane.xy;
                float crush = max(fa.w, fb.w);

"""
s = s[:a] + new + s[b:]

a = s.index('                half3 rgb = 0; half alpha = 0;')
b = s.index('                return half4(rgb, alpha);')
new = r"""                half3 rgb = 0; half alpha = 0;
                // each shard shows the cell slightly out of register and at its own brightness
                if (broken > 0.02 && dot(shift, shift) > 1e-10)
                {
                    half3 behind = SampleSceneColor(saturate(uv + shift));
                    behind *= 0.86 + 0.3 * shardId;
                    rgb = behind * broken; alpha = broken;
                }
                float blood = _Fx.w > 0.001 ? Blood(m, _ImpactB.w, _ImpactB.xy) * _Fx.w : 0.0;
                half3 bloodColour = half3(0.105, 0.004, 0.006) * (0.5 + 0.7 * Noise(m * 420.0));
                rgb = rgb * (1 - blood * 0.94) + bloodColour * blood * 0.94; alpha = alpha + (1 - alpha) * blood * 0.94;
                rgb = rgb * (1 - ui.a) + ui.rgb; alpha = alpha + (1 - alpha) * ui.a;
                // the panel itself: pooled liquid crystal and dead columns sit over the picture and the site alike
                float4 panel = PanelDamage(m, uv, _ImpactB.xy, _ImpactB.z, time);
                float4 hairline = PanelDamage(m, uv, _ImpactA.xy, _ImpactA.z * 0.45, time);
                panel = panel.a > hairline.a ? panel : hairline;
                rgb = rgb * (1 - panel.a) + panel.rgb * panel.a; alpha = alpha + (1 - alpha) * panel.a;
                // hairlines: a dark fissure with one bright edge, and frosted glass where it was struck
                float frost = crush * (0.45 + 0.55 * Noise(m * 2600.0));
                half3 frostColour = half3(0.55, 0.62, 0.64);
                rgb = rgb * (1 - frost * 0.8) + frostColour * frost * 0.8; alpha = alpha + (1 - alpha) * frost * 0.8;
                rgb = rgb * (1 - lines * 0.88) + half3(0.012, 0.016, 0.018) * lines * 0.88; alpha = alpha + (1 - alpha) * lines * 0.88;
                float edge = saturate(glint - lines * 0.6) * (0.55 + 0.45 * Noise(m * 900.0));
                rgb += half3(0.78, 0.9, 0.93) * edge * 0.95; alpha = saturate(alpha + edge * 0.9);
                // white-out at the moment of impact
                float flash = _Fx.z;
                rgb += half3(0.9, 0.95, 1.0) * flash; alpha = saturate(alpha + flash);
"""
s = s[:a] + new + s[b:]
open(p, 'w', encoding='utf-8').write(s)
print('patched', s.count('Fracture('))
