using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace SpellBrawl
{
    // Cache synthesized envelopes and the individual press/release recordings
    // separately so their playback rates and timing remain independent.
    internal sealed class LocalAudio : IDisposable
    {
        const int Rate = 24000;
        readonly AudioSource menu, battle;
        readonly GameSettings settings;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<AudioClip, float[]> recordings = new Dictionary<AudioClip, float[]>();
        readonly Dictionary<string, int> previous = new Dictionary<string, int>();
        readonly System.Random takes = new System.Random();
        readonly Dictionary<string, double> last = new Dictionary<string, double>();
        readonly System.Random noise = new System.Random(147);
        readonly float[] samples = new float[Rate*3];
        int length;
        public bool Muted => settings.Muted;

        public LocalAudio(GameObject camera, GameSettings settings)
        {
            this.settings = settings;
            menu = camera.AddComponent<AudioSource>();
            battle = camera.AddComponent<AudioSource>();
            menu.playOnAwake = battle.playOnAwake = false;
            settings.AudioChanged += ApplyVolumes;
            ApplyVolumes();
            // Browser decoders can finish asynchronously after LoadAudioData.
            foreach (var name in new[] { "hi75-soft", "ps5-dull", "sd-resonant" })
            {
                var sprite = Resources.Load<AudioClip>("Buttons/" + name);
                if (sprite && sprite.loadState == AudioDataLoadState.Unloaded) sprite.LoadAudioData();
            }
        }

        void ApplyVolumes()
        {
            menu.mute = battle.mute = settings.Muted;
            menu.volume = .6f*settings.MasterVolume*settings.UiVolume;
            battle.volume = .6f*settings.MasterVolume*settings.BattleVolume;
        }

        internal static bool IsMenuCue(string cue) => cue is "click" or "back" or "pick" or "ready" or "join";

        public void Toggle()
        {
            settings.Muted = !settings.Muted;
            settings.Save();
            Play("click");
        }

        public void Play(string cue)
        {
            var source = IsMenuCue(cue) ? menu : battle;
            if (Muted || source.volume<=0 || !Application.isFocused) return;
            double now = Time.realtimeSinceStartupAsDouble;
            double cooldown = cue switch
            {
                "hurt" => .16, "hit" => .075, "zone" => 1.3, "shoot" => .068,
                "death" => .19, "ult" => .17, _ => .04
            };
            if (last.TryGetValue(cue, out double at) && now-at < cooldown) return;
            last[cue] = now;
            switch (cue)
            {
                case "click":
                    Button("hi75-soft",7,false,0,.42f,.91);
                    Button("hi75-soft",7,true,.056,.24f,1.05);
                    return;
                case "back": Button("ps5-dull",7,true,0,.4f,.74); break;
                case "pick": Button("sd-resonant",6,true,0,.46f,1); break;
                case "ready": Button("sd-resonant",6,false,0,.4f,.98); break;
            }
            if (!clips.TryGetValue(cue, out var clip))
            {
                Array.Clear(samples, 0, length);
                length = 0;
                Compose(cue);
                clip = AudioClip.Create(cue, length, 1, Rate, false);
                var pcm = new float[length];
                Array.Copy(samples, pcm, length);
                clip.SetData(pcm, 0);
                clips.Add(cue, clip);
            }
            source.PlayOneShot(clip);
        }

        void Button(string key, int count, bool release, double when, float level, double rate)
        {
            int take = 1 + takes.Next(count);
            if (previous.TryGetValue(key, out int lastTake) && lastTake == take) take = take % count + 1;
            previous[key] = take;
            string id = key + (release ? "-up-" : "-down-") + take;
            if (!clips.TryGetValue(id, out var clip))
            {
                clip = Slice(Resources.Load<AudioClip>("Buttons/" + key), id, take + (release ? .2 : 0), when, rate);
                if (!clip)
                {
                    // A soft triangle click while the recording is unavailable.
                    Array.Clear(samples, 0, length);
                    length = 0;
                    Tone(when,490*rate,130*rate,.09,.42,Wave.Triangle,.002);
                    clip = AudioClip.Create(id, length, 1, Rate, false);
                    var pcm = new float[length];
                    Array.Copy(samples, pcm, length);
                    clip.SetData(pcm, 0);
                }
                clips.Add(id, clip);
            }
            menu.PlayOneShot(clip, level);
        }

        // Preserve the original stereo channels. Bake playbackRate and the
        // delayed key-up into each slice so overlapping one-shots share a source.
        AudioClip Slice(AudioClip sprite, string id, double start, double delay, double rate)
        {
            if (!sprite) return null;
            if (sprite.loadState == AudioDataLoadState.Unloaded) sprite.LoadAudioData();
            if (sprite.loadState != AudioDataLoadState.Loaded) return null;
            int hz = sprite.frequency, channels = sprite.channels;
            int offset = (int)Round(start*hz), count = (int)Round(.18*hz);
            if (count < 2 || offset + count > sprite.samples) return null;
            // WebGL reads the beginning of a recording on GetData. Read each
            // sprite once and perform sample-accurate seeking in managed code.
            if (!recordings.TryGetValue(sprite, out var raw))
            {
                raw = new float[sprite.samples*channels];
                if (!sprite.GetData(raw, 0)) return null;
                recordings.Add(sprite, raw);
            }
            int pad = (int)Round(delay*hz), frames = (int)Ceiling(count/rate);
            var pcm = new float[(pad+frames)*channels];
            for (int i = 0; i < frames; ++i)
            {
                double index = i*rate;
                int a = (int)index, b = Min(a+1, count-1);
                for (int c = 0; c < channels; ++c)
                    pcm[(pad+i)*channels+c] = Mathf.Lerp(raw[(offset+a)*channels+c], raw[(offset+b)*channels+c], (float)(index-a));
            }
            var clip = AudioClip.Create(id, pad+frames, channels, hz, false);
            clip.SetData(pcm, 0);
            return clip;
        }

        public void Dispose()
        {
            settings.AudioChanged -= ApplyVolumes;
            void Release(UnityEngine.Object item)
            {
                if (!item) return;
                if (Application.isPlaying) UnityEngine.Object.Destroy(item);
                else UnityEngine.Object.DestroyImmediate(item);
            }
            foreach (var clip in clips.Values) Release(clip);
            Release(menu);
            Release(battle);
        }

        enum Wave { Sine, Triangle, Saw, Noise }

        void Tone(double start, double hz, double end, double duration, double level,
            Wave wave = Wave.Sine, double attack = .006)
        {
            int offset = (int)(start*Rate), count = (int)(duration*Rate), rise = (int)(attack*Rate);
            length = Max(length,offset+count);
            double gain = level, drop = Pow(.0001/level, 1.0/(count-rise));
            double phase = 0, filter1 = 0, filter2 = 0;
            double sweep = count*(wave == Wave.Noise ? .75 : .78);
            double ratio = Pow(end/hz,1/sweep);
            for (int i = 0; i < count; ++i)
            {
                double amp = i < rise ? level*i/rise : gain;
                double value;
                if (wave == Wave.Noise)
                {
                    // Band-pass biquad, Q=.85, sweeping center frequency.
                    double angle = 2*PI*hz/Rate, alpha = Sin(angle)/1.7;
                    double x = (noise.NextDouble()*2-1)*alpha/(1+alpha);
                    value = x + filter1;
                    filter1 = filter2 + 2*Cos(angle)*value/(1+alpha);
                    filter2 = -x - (1-alpha)*value/(1+alpha);
                }
                else
                {
                    value = wave == Wave.Triangle ? 1-4*Abs(phase-.5) :
                        wave == Wave.Saw ? 2*phase-1 : Sin(phase*2*PI);
                    phase += hz/Rate;
                    phase -= Floor(phase);
                }
                samples[offset+i] += (float)(value*amp);
                if (i >= rise) gain *= drop;
                if (i < sweep) hz *= ratio;
            }
        }

        void Swish(double t, double hz, double end, double duration, double level, double attack = .012)
            => Tone(t,hz,end,duration,level,Wave.Noise,attack);

        void Chime(double t, double hz, double level, double duration = .46)
        {
            Tone(t,hz,hz,duration,level);
            Tone(t,2.01*hz,2*hz,.55*duration,.29*level);
        }

        void Compose(string cue)
        {
            switch (cue)
            {
                case "back": Tone(0,290,146,.14,.105); break;
                case "pick": Chime(0,659,.115,.3); Chime(.057,988,.085); break;
                case "ready": Chime(0,587,.11); Chime(.075,880,.13); break;
                case "join": Chime(0,440,.14,.28); Chime(.085,659,.13); break;
                case "count": Tone(0,178,86,.18,.24); Chime(0,523,.105,.28); break;
                case "start":
                    Swish(0,720,3400,.52,.21,.085);
                    Tone(.07,188,54,.56,.32);
                    Chime(0,523,.145,.82); Chime(.05,784,.145,.82); Chime(.1,1047,.145,.82);
                    break;
                case "win":
                    int[] up = {392,523,659,784,1047};
                    for (int i = 0; i < up.Length; ++i)
                    {
                        Chime(i*.125,up[i],.18,i==4?1.7:.67);
                        Tone(i*.125,up[i]*.5,up[i]*.5,.76,.14,Wave.Triangle);
                    }
                    break;
                case "lose":
                    int[] down = {392,349,294,196};
                    for (int i = 0; i < down.Length; ++i)
                    {
                        Tone(i*.17,down[i],down[i]*.98,.84,.13,Wave.Triangle);
                        Tone(i*.17,down[i]*.5,down[i]*.5,.94,.15);
                    }
                    break;
                case "jump": Tone(0,183,543,.23,.145,Wave.Triangle); Swish(0,510,1550,.24,.21); break;
                case "shoot": Tone(0,525,93,.205,.145,Wave.Triangle); Swish(0,2850,510,.18,.18); break;
                case "cast":
                    Tone(0,220,760,.33,.128,Wave.Triangle,.054);
                    Swish(0,540,2550,.36,.31,.073); Chime(.089,880,.062);
                    break;
                case "ice":
                    Swish(0,4800,1300,.5,.16);
                    Chime(0,1175,.052); Chime(.038,1568,.052); Chime(.076,2349,.052); Chime(.114,1760,.052);
                    break;
                case "fire":
                    Swish(0,320,1750,.74,.58,.095); Tone(0,183,47,.52,.245,Wave.Triangle);
                    for (int i = 0; i < 6; ++i) Swish(i*.046,3000,900,.078,.13,.002);
                    break;
                case "shock":
                    for (int i = 0; i < 4; ++i)
                    {
                        Swish(i*.038,3700,550,.105,.23,.003);
                        Tone(i*.038,260,86+i*48,.15,.075,Wave.Saw);
                    }
                    break;
                case "warp":
                    Swish(0,350,3600,.3,.21,.112); Tone(0,193,1280,.21,.168,Wave.Sine,.102);
                    Tone(.13,960,118,.32,.11);
                    break;
                case "hit": Swish(0,2020,390,.16,.27,.002); Tone(0,226,73,.2,.23,Wave.Triangle,.003); break;
                case "hurt": Swish(0,1180,105,.32,.48); Tone(0,184,51,.32,.32,Wave.Triangle); Tone(.022,112,52,.25,.2); break;
                case "death": Swish(0,2130,220,.72,.35); Tone(0,434,56,.87,.2,Wave.Triangle); Tone(.035,581,84,.78,.14); break;
                case "zone": Tone(0,134,73,.27,.25,Wave.Triangle); Tone(.165,134,73,.27,.25,Wave.Triangle); break;
                case "ult":
                    Tone(0,138,575,.31,.22,Wave.Triangle,.129); Swish(0,430,3620,.39,.37,.153);
                    Tone(.188,162,46,.85,.36); Swish(.188,2450,145,.85,.34);
                    foreach (int hz in new[] {392,588,784}) Chime(.2,hz,.103,1.22);
                    break;
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
        }
    }
}
