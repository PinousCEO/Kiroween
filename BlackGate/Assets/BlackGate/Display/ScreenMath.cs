using System;
using System.Collections.Generic;
using System.Numerics;

namespace LivingPartner.Shared
{
    /// <summary>Orthonormal frame of a display in some world: origin at centre, +x right, +y up, +z INTO the screen.</summary>
    public struct MonitorFrame
    {
        public Vector3 origin, x, y, z;
        public float widthM, heightM;

        public static MonitorFrame FromCorners(Vector3 tl, Vector3 tr, Vector3 bl, Vector3 br)
        {
            var f = new MonitorFrame();
            f.origin = (tl + tr + bl + br) * 0.25f;
            Vector3 xr = (tr - tl) + (br - bl);
            Vector3 yr = (tl - bl) + (tr - br);
            f.widthM = xr.Length() * 0.5f; f.heightM = yr.Length() * 0.5f;
            f.x = Vector3.Normalize(xr);
            f.y = Vector3.Normalize(yr - f.x * Vector3.Dot(yr, f.x));
            f.z = Vector3.Cross(f.x, f.y);
            return f;
        }



        public Vector3 ToLocal(Vector3 world) { var d = world - origin; return new Vector3(Vector3.Dot(d, x), Vector3.Dot(d, y), Vector3.Dot(d, z)); }
        public Vector3 ToWorld(Vector3 local) => origin + x * local.X + y * local.Y + z * local.Z;
        public Vector3 DirToLocal(Vector3 w) => new Vector3(Vector3.Dot(w, x), Vector3.Dot(w, y), Vector3.Dot(w, z));
        public Vector3 DirToWorld(Vector3 l) => x * l.X + y * l.Y + z * l.Z;


        /// <summary>Residual (m) between the measured 4 corners and the fitted rectangle. Large values mean a bad calibration.</summary>
        public float Residual(Vector3 tl, Vector3 tr, Vector3 bl, Vector3 br)
        {
            float hw = widthM * 0.5f, hh = heightM * 0.5f;
            float r = 0;
            r = Math.Max(r, Vector3.Distance(tl, ToWorld(new Vector3(-hw, hh, 0))));
            r = Math.Max(r, Vector3.Distance(tr, ToWorld(new Vector3(hw, hh, 0))));
            r = Math.Max(r, Vector3.Distance(bl, ToWorld(new Vector3(-hw, -hh, 0))));
            r = Math.Max(r, Vector3.Distance(br, ToWorld(new Vector3(hw, -hh, 0))));
            return r;
        }

        /// <summary>Ray/plane hit. Returns false when the ray is parallel or points away. local = hit in the display frame.</summary>
        public bool Raycast(Vector3 rayOrigin, Vector3 rayDir, out Vector3 local, out float distance)
        {
            local = default; distance = 0;
            float denom = Vector3.Dot(rayDir, z);
            if (Math.Abs(denom) < 1e-6f) return false;
            float t = Vector3.Dot(origin - rayOrigin, z) / denom;
            if (t <= 0) return false;
            distance = t;
            local = ToLocal(rayOrigin + rayDir * t);
            return true;
        }
    }

    /// <summary>
    /// The chain MR world -> display plane (m) -> normalised UV -> Windows physical pixel -> window client coordinates.
    /// Each step is a separate, individually tested function; nothing assumes that the physical arrangement of
    /// the monitors matches the Windows arrangement.
    /// </summary>
    public static class ScreenMath
    {
        /// <summary>Off-axis frustum extents at the near plane for an eye at eyeLocal (display frame, z &lt; 0) looking through a rectangle on z = 0.</summary>
        public static void OffAxis(Vector3 eyeLocal, float left, float right, float bottom, float top, float near,
            out float l, out float r, out float b, out float t)
        {
            float d = Math.Max(0.02f, -eyeLocal.Z);
            float k = near / d;
            l = (left - eyeLocal.X) * k; r = (right - eyeLocal.X) * k; b = (bottom - eyeLocal.Y) * k; t = (top - eyeLocal.Y) * k;
        }
    }

    /// <summary>NTP-style clock offset estimator: hostTime ~= localTime + Offset. Keeps the lowest-RTT samples.</summary>
    public sealed class ClockSync
    {
        readonly List<(double rtt, double offset)> _samples = new List<(double, double)>();
        public double Offset { get; private set; }
        public double Rtt { get; private set; } = double.MaxValue;
        public int Count => _samples.Count;
        public bool Synced => _samples.Count >= 3;

        public void AddSample(double localSend, double hostTime, double localRecv)
        {
            double rtt = localRecv - localSend;
            if (rtt < 0) return;
            double offset = hostTime - (localSend + rtt * 0.5);
            _samples.Add((rtt, offset));
            if (_samples.Count > 24) _samples.RemoveAt(0);
            double best = double.MaxValue; double sum = 0; int n = 0;
            foreach (var s in _samples) if (s.rtt < best) best = s.rtt;
            foreach (var s in _samples) if (s.rtt <= best * 1.5 + 0.002) { sum += s.offset; n++; }
            Offset = sum / Math.Max(1, n); Rtt = best;
        }

        public double ToHost(double local) => local + Offset;
    }
}
