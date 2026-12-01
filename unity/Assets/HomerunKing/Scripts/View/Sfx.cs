// Sfx.cs — 효과음 재생: 이름으로 한 번 재생(볼륨·피치 살짝 흔들어 반복감 줄임) + 관중 웅성임 루프
using System.Collections.Generic;
using UnityEngine;

namespace HomerunKing.View
{
    public class Sfx : MonoBehaviour
    {
        public AudioClip[] clips;
        public float crowdVolume = 0.35f;
        static Sfx I;
        readonly Dictionary<string, AudioClip> map = new Dictionary<string, AudioClip>();
        readonly List<AudioSource> pool = new List<AudioSource>();
        AudioSource crowd;

        void Awake()
        {
            I = this;
            foreach (var c in clips) if (c) map[c.name] = c;
            for (int i = 0; i < 10; i++) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; pool.Add(s); }
            if (map.TryGetValue("crowd_loop", out var loop)) { crowd = gameObject.AddComponent<AudioSource>(); crowd.clip = loop; crowd.loop = true; crowd.volume = crowdVolume * Settings.Crowd; crowd.Play(); }
        }
        public static void ApplyVolume() { if (I && I.crowd) I.crowd.volume = I.crowdVolume * Settings.Crowd; }
        public static void Play(string name, float vol = 1, float pitchVar = 0.04f)
        {
            if (I == null || !I.map.TryGetValue(name, out var c)) return;
            AudioSource src = I.pool[0];
            foreach (var s in I.pool) if (!s.isPlaying) { src = s; break; }
            src.pitch = 1 + Random.Range(-pitchVar, pitchVar); src.PlayOneShot(c, vol * Settings.Sfx);
        }
        // 관중 함성을 잠깐 키웠다가 돌아오기 (홈런 등)
        public static void Swell(float to, float dur) { if (I && I.crowd) I.StartCoroutine(I.SwellCo(to, dur)); }
        System.Collections.IEnumerator SwellCo(float to, float dur)
        {
            float t = 0; while (t < dur) { t += Time.deltaTime; crowd.volume = Mathf.Lerp(crowdVolume, to, Mathf.Sin(Mathf.PI * t / dur)) * Settings.Crowd; yield return null; }
            crowd.volume = crowdVolume * Settings.Crowd;
        }
    }
}
