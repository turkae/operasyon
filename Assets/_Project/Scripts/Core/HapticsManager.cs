using System;
using UnityEngine;

namespace Joak.Core
{
    /// <summary>Android VibrationEffect (API 26+) üzerinden dokunsal geri bildirim.</summary>
    public sealed class HapticsManager : MonoBehaviour
    {
        public static HapticsManager Instance { get; private set; }

#if UNITY_ANDROID && !UNITY_EDITOR
        private AndroidJavaObject vibrator;
        private AndroidJavaClass effectClass;
#endif
        private float nextFireTime;
        private bool rumbling;

        private bool Allowed => GameManager.Instance == null || GameManager.Instance.Settings.haptics;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(this);
                return;
            }

            Instance = this;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using (var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer"))
                using (var activity = player.GetStatic<AndroidJavaObject>("currentActivity"))
                using (var version = new AndroidJavaClass("android.os.Build$VERSION"))
                {
                    if (version.GetStatic<int>("SDK_INT") >= 31)
                    {
                        using (var manager = activity.Call<AndroidJavaObject>("getSystemService", "vibrator_manager"))
                            vibrator = manager.Call<AndroidJavaObject>("getDefaultVibrator");
                    }
                    else
                    {
                        vibrator = activity.Call<AndroidJavaObject>("getSystemService", "vibrator");
                    }
                }

                effectClass = new AndroidJavaClass("android.os.VibrationEffect");
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning($"[Haptik] Kullanılamıyor: {exception.Message}");
                vibrator = null;
            }
#endif
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            StopRumble();
#if UNITY_ANDROID && !UNITY_EDITOR
            vibrator?.Dispose();
            effectClass?.Dispose();
#endif
            Instance = null;
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused) StopRumble();
        }

        public void Fire()
        {
            if (Time.unscaledTime < nextFireTime) return;
            nextFireTime = Time.unscaledTime + 0.06f;
            OneShot(18, 190);
        }

        public void UiTap() => OneShot(10, 90);

        public void Damage() => Waveform(new long[] { 0, 40, 60, 55 }, new[] { 0, 220, 0, 255 }, -1);

        public void Explosion() => Waveform(new long[] { 0, 90, 30, 160 }, new[] { 0, 255, 0, 160 }, -1);

        public void StartRumble()
        {
            if (rumbling || !Allowed) return;
            rumbling = true;
            Waveform(new long[] { 0, 35, 55 }, new[] { 0, 60, 0 }, 0);
        }

        public void StopRumble()
        {
            if (!rumbling) return;
            rumbling = false;
#if UNITY_ANDROID && !UNITY_EDITOR
            vibrator?.Call("cancel");
#endif
        }

        private void OneShot(long milliseconds, int amplitude)
        {
            if (!Allowed) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (vibrator == null) return;
            try
            {
                using (var effect = effectClass.CallStatic<AndroidJavaObject>("createOneShot", milliseconds, amplitude))
                    vibrator.Call("vibrate", effect);
            }
            catch (AndroidJavaException)
            {
                // Bu çağrı Unity'nin VIBRATE iznini manifest'e eklemesini de sağlar.
                Handheld.Vibrate();
            }
#endif
        }

        private void Waveform(long[] timings, int[] amplitudes, int repeat)
        {
            if (!Allowed) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            if (vibrator == null) return;
            try
            {
                using (var effect = effectClass.CallStatic<AndroidJavaObject>("createWaveform", timings, amplitudes, repeat))
                    vibrator.Call("vibrate", effect);
            }
            catch (AndroidJavaException exception)
            {
                Debug.LogWarning($"[Haptik] {exception.Message}");
            }
#endif
        }
    }
}
