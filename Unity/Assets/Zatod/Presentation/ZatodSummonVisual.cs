using System;
using System.Linq;
using UnityEngine;
using Zatod.Animation;

namespace Zatod.Presentation
{
    public sealed class ZatodSummonVisual : MonoBehaviour
    {
        ZatodAtlasGraphic graphic;
        HeroAnimationSetData set;
        HeroAnimationClipData clip;
        AudioSource audioSource;
        double started, previous;
        float scale;
        bool repeat, sound;
        public float Duration => clip?.DurationSeconds ?? 0;
        public int CurrentFrame => graphic?.CurrentFrame ?? -1;
        public void Initialize(string resource, float width, bool playSound)
        {
            set = JsonUtility.FromJson<HeroAnimationSetData>(Resources.Load<TextAsset>("Zatod/" + resource + "/AnimationSet").text);
            gameObject.AddComponent<CanvasRenderer>();
            graphic = gameObject.AddComponent<ZatodAtlasGraphic>(); graphic.Initialize(set.AtlasResource);
            scale = width / set.CanvasWidth; sound = playSound;
            if (sound) { audioSource = gameObject.AddComponent<AudioSource>(); audioSource.playOnAwake = false; audioSource.spatialBlend = 0; }
        }
        public void Play(string action, bool loop)
        {
            clip = set.Clips.First(c => c.State == action); repeat = loop;
            started = Time.unscaledTimeAsDouble; previous = -1;
            if (audioSource != null) audioSource.Stop();
            gameObject.SetActive(true); Update();
        }
        void Update()
        {
            if (clip == null) return;
            double elapsed = Time.unscaledTimeAsDouble - started;
            double sample = repeat ? elapsed % clip.DurationSeconds : Math.Min(elapsed, clip.DurationSeconds - .00001);
            if (sample < previous) previous = -1;
            graphic.Sample(clip.State, clip.FrameIndex((float)sample), scale);
            var bounds = graphic.PixelBounds; var rect = (RectTransform)transform;
            rect.sizeDelta = new Vector2(bounds.size.x, bounds.size.y) * scale;
            rect.pivot = new Vector2(-bounds.min.x / bounds.size.x, -bounds.min.y / bounds.size.y);
            if (sound) foreach (var cue in clip.AudioCues)
                if (cue.Time > previous && cue.Time <= sample)
                {
                    var audio = Resources.Load<AudioClip>(cue.Resource); if (audio != null) audioSource.PlayOneShot(audio);
                }
            previous = sample;
        }
        void OnDisable() { if (audioSource != null) audioSource.Stop(); }
    }
}
