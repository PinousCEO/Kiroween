using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace BlackGate
{
    // The QuestApp camera adapter from Yonder (MetaVR_Hack 53f978a), scoped to an active monitor survey.
    // CPU frames and calibration rays remain on the headset.
    sealed class QuestLens : IDisposable
    {
        internal struct Frame
        {
            public int width, height;
            public float fx, fy, cx, cy;
            public double timestamp;
            public Vector3 position;
            public Quaternion rotation;
        }

        readonly Camera head;
        readonly ARCameraManager manager;
        readonly ARRaycastManager rays;
        readonly List<ARRaycastHit> hits = new List<ARRaycastHit>(2);
        NativeArray<byte> pixels;
        public byte[] Rgba { get; private set; }
        Vector3 offset = new Vector3(-.0324f,-.0171f,.0632f);
        Quaternion lensRotation = new Quaternion(.09908f,.00403f,.00083f,.99507f);
        bool lensRead, restarted, reenable, cameraAsked, cameraGrantSeen, sceneAsked;
        float noFrameSince=-1;
        public bool CameraDenied { get; private set; }
        public bool DepthDenied { get; private set; }
        const string HeadsetCamera = "horizonos.permission.HEADSET_CAMERA", Scene = "com.oculus.permission.USE_SCENE";

        public QuestLens(Camera head)
        {
            this.head=head;
            manager=head.GetComponent<ARCameraManager>();
            rays=head.GetComponentInParent<ARRaycastManager>();
        }

        public bool RequestCamera()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            // MetaOpenXRCameraSubsystem.Start tests this exact Horizon permission. The normal
            // Android camera grant by itself cannot initialize the Quest passthrough image stream.
            if (Permission.HasUserAuthorizedPermission(HeadsetCamera))
            {
                if (cameraAsked && !cameraGrantSeen && manager && manager.isActiveAndEnabled)
                {
                    // The provider remembers NoPermission from its first Start. Recheck the new
                    // grant immediately; the passthrough layer is restored in the same frame.
                    manager.enabled=false;
                    manager.enabled=true;
                    Debug.Log("KIROWEEN monitor scan: headset camera grant confirmed; camera subsystem restarted.");
                }
                cameraGrantSeen=true; CameraDenied=false;
                return true;
            }
            if(cameraGrantSeen) { cameraGrantSeen=false; cameraAsked=false; }
            if (!cameraAsked)
            {
                cameraAsked=true;
                var callback=new PermissionCallbacks();
                callback.PermissionDenied += permission => CameraDenied=permission==HeadsetCamera;
                callback.PermissionRequestDismissed += permission => CameraDenied=permission==HeadsetCamera;
                Debug.Log("KIROWEEN monitor scan: requesting horizonos.permission.HEADSET_CAMERA");
                Permission.RequestUserPermission(HeadsetCamera,callback);
            }
#else
            CameraDenied=true;
#endif
            return false;
        }

        public bool RequestDepth(bool promptIfMissing=false)
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (!rays) { DepthDenied=true; return false; }
            if (Permission.HasUserAuthorizedPermission(Scene))
            { rays.enabled=true; DepthDenied=false; return true; }
            if (promptIfMissing && !sceneAsked)
            {
                sceneAsked=true;
                var callback=new PermissionCallbacks();
                callback.PermissionDenied += permission => DepthDenied=permission==Scene;
                callback.PermissionRequestDismissed += permission => DepthDenied=permission==Scene;
                Permission.RequestUserPermission(Scene,callback);
            }
#endif
            return false;
        }

        public bool Depth(Vector3 from, Vector3 toward, float maximum, out Vector3 point)
        {
            point=default;
            if (!rays || !rays.enabled || toward.sqrMagnitude<.0001f) return false;
            hits.Clear();
            if (!rays.Raycast(new Ray(from,toward.normalized),hits,TrackableType.Depth) ||
                hits.Count==0 || hits[0].distance>maximum) return false;
            point=hits[0].pose.position;
            return true;
        }

        void ReadLensPose()
        {
            lensRead=true;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var player=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=player.GetStatic<AndroidJavaObject>("currentActivity");
                using var cameras=activity.Call<AndroidJavaObject>("getSystemService","camera");
                using var keys=new AndroidJavaClass("android.hardware.camera2.CameraCharacteristics");
                using var translation=keys.GetStatic<AndroidJavaObject>("LENS_POSE_TRANSLATION");
                using var rotation=keys.GetStatic<AndroidJavaObject>("LENS_POSE_ROTATION");
                foreach (string id in cameras.Call<string[]>("getCameraIdList"))
                {
                    using var data=cameras.Call<AndroidJavaObject>("getCameraCharacteristics",id);
                    var t=data.Call<float[]>("get",translation);
                    var r=data.Call<float[]>("get",rotation);
                    if (t==null || r==null || t.Length<3 || r.Length<4 || t[0]>=0) continue;
                    offset=new Vector3(t[0],t[1],-t[2]);
                    lensRotation=Quaternion.Inverse(new Quaternion(-r[0],-r[1],r[2],r[3])) * Quaternion.Euler(180,0,0);
                    break;
                }
            }
            catch (Exception e) { Debug.LogWarning("Monitor camera lens uses Yonder Quest 3 defaults: "+e.Message); }
#endif
        }

        public bool Read(out Frame frame)
        {
            frame=default;
            if (!manager) return false;
            if (reenable) { manager.enabled=true; reenable=false; return false; }
            if (manager.subsystem==null || !manager.subsystem.running) return false;
            if (!lensRead) ReadLensPose();
            if (!manager.TryAcquireLatestCpuImage(out var image))
            {
                if (noFrameSince<0) noFrameSince=Time.unscaledTime;
                if (!restarted && Time.unscaledTime-noFrameSince>2f)
                { restarted=true; manager.enabled=false; reenable=true; }
                return false;
            }
            using (image)
            {
                var conv = new XRCpuImage.ConversionParams(image,TextureFormat.RGBA32,XRCpuImage.Transformation.None);
                int w=image.width, h=image.height, length=image.GetConvertedDataSize(conv);
                if (length!=w*h*4) return false;
                if (!pixels.IsCreated || pixels.Length!=length)
                {
                    if (pixels.IsCreated) pixels.Dispose();
                    pixels=new NativeArray<byte>(length,Allocator.Persistent);
                    Rgba=new byte[length];
                }
                image.Convert(conv,pixels);
                pixels.CopyTo(Rgba);
                float fx=865.65f, fy=865.65f, cx=643.28f, cy=640.90f, rw=1280, rh=1280;
                if (manager.TryGetIntrinsics(out var k) && k.focalLength.x>100 && k.resolution.x>0)
                { fx=k.focalLength.x; fy=k.focalLength.y; cx=k.principalPoint.x; cy=k.principalPoint.y; rw=k.resolution.x; rh=k.resolution.y; }
                float scale=w/rw;
                frame=new Frame { width=w, height=h, timestamp=image.timestamp, fx=fx*scale, fy=fy*scale,
                    cx=cx*scale, cy=cy*scale-(rh*scale-h)*.5f, position=head.transform.TransformPoint(offset),
                    rotation=head.transform.rotation*lensRotation };
            }
            return true;
        }

        public void ReleaseFrames()
        {
            if (pixels.IsCreated) pixels.Dispose();
            Rgba=null;
            if (reenable && manager) manager.enabled=true;
            reenable=false;
            noFrameSince=-1;
            restarted=false;
        }
        public void Dispose() => ReleaseFrames();
    }
}
