using UnityEngine;

namespace BlackGate
{
    // A pinch arms the pull. Both wrist travel and its travel relative to the
    // head must point inward. Retracting an open casting hand never activates it.
    sealed class RecallPull
    {
        bool held, fired;
        float started, lastSample;
        Vector3 startWrist, startEye;

        public void Reset() { held = fired = false; }

        public bool Sample(Vector3 wrist, Vector3 eye, float now, bool pinched)
        {
            if (!pinched || now - lastSample > .15f) Reset();
            lastSample = now;
            if (!pinched) return false;
            if (!held)
            {
                held = true; started = now; startWrist = wrist; startEye = eye;
                return false;
            }
            if (fired || now - started > 1.2f || now - started < .05f) return false;
            Vector3 inward = (startEye - Vector3.up * .12f - startWrist).normalized;
            Vector3 travel = wrist - startWrist;
            if (Vector3.Dot(travel, inward) < .07f || Vector3.Dot(travel - (eye - startEye), inward) < .09f)
                return false;
            fired = true;
            return true;
        }
    }
}
