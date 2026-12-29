using System;
using System.Collections.Generic;
using UnityEngine;
using static System.Math;

namespace SpellBrawl
{
    // Imported spell clips belong to Resources. Only the synthesized cues and
    // button slices in clips are owned and destroyed by this session.
    internal sealed class LocalAudio : IDisposable
    {
        const int Rate = 24000;
        readonly AudioSource menu, battle;
        readonly GameSettings settings;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, AudioClip> spells = new();
        readonly Dictionary<AudioClip, float[]> recordings = new Dictionary<AudioClip, float[]>();
        readonly Dictionary<string, int> previous = new Dictionary<string, int>();
        readonly System.Random takes = new System.Random();
        readonly Dictionary<(string owner, string cue), double> last = new();
        readonly System.Random noise = new System.Random(147);
        readonly float[] samples = new float[Rate*3];
        int length;
        public bool Muted => settings.Muted;

        public LocalAudio(GameObject camera, GameSettings settings)
        {
            this.settings = settings;
            var channels = camera.GetComponents<AudioSource>();
            menu = channels[0];
            battle = channels[1];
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

        static string Impact(string id) => id is "fireball" or "geyser" or "meteor" or "mine" or "bomb"
            or "blackhole" or "leap" or "quake" or "ricochet" or "mirror" or "anvil" ? id + "-impact" : null;

        internal void PrepareBattle(PlayerState[] players)
        {
            last.Clear();
            PrepareSpell("bolt");
            foreach (var player in players)
                foreach (string pick in player.picks ?? Array.Empty<string>()) PrepareSpell(pick);
        }

        // Load each active card once, even when several players picked it.
        internal void PrepareSpell(string id)
        {
            if (id is null or "ice" or "frost" or "blizzard" or "mute" || spells.ContainsKey(id)) return;
            for (int i = 0; i < Cards.ItemStart; ++i)
                if (Cards.All[i].id == id)
                {
                    Load(id);
                    Load(Impact(id));
                    return;
                }

            void Load(string cue)
            {
                if (cue == null) return;
                var clip = Resources.Load<AudioClip>("Spells/" + cue);
                if (!clip) return;
                if (clip.loadState == AudioDataLoadState.Unloaded) clip.LoadAudioData();
                spells[cue] = clip;
            }
        }

        internal AudioClip SpellClip(BattleEvent e, string player, string preview = null)
        {
            if (e.seen || string.IsNullOrEmpty(e.owner)) return null;
            if (preview != null && (e.owner != player || e.spell != preview)) return null;
            string cue = e.kind switch
            {
                "shoot" when e.spell == "bolt" => "bolt",
                "cast" => e.spell,
                "burst" => Impact(e.spell),
                _ => null
            };
            return cue != null && spells.TryGetValue(cue,out var clip) ? clip : null;
        }

        // Use the event origin, not the caster's current position or camera zoom.
        // Keep the near field flat and reach 1/3 at the original arena radius.
        internal static float DistanceGain(Point source, Point listener)
        {
            const double near = 4;
            double distance = Maps.Hypot(source.x-listener.x,source.z-listener.z);
            double t = Max(0,distance-near)/(Match.InitialRadius-near);
            return (float)(1/(1+2*t*t));
        }

        internal (AudioClip clip, float gain) NextCombat(BattleEvent e, string player, Point listener,
            double now, string preview = null)
        {
            if (e.seen) return default;
            AudioClip clip;
            if (preview == null && e.kind is "hit" or "death" or "jump")
            {
                string actor = e.kind == "jump" ? e.owner : e.target;
                string cue = e.kind == "hit" && e.target == player ? "hurt" : e.kind;
                if (!TakeCue(actor,cue,now)) return default;
                clip = Synthesized(cue);
            }
            else
            {
                clip = SpellClip(e,player,preview);
                if (!clip || !TakeCue(e.owner,clip.name,now)) return default;
            }
            return (clip,preview == null ? DistanceGain(e,listener) : 1f);
        }

        internal void PlayCombat(BattleEvent e, string player, Point listener, string preview = null)
        {
            if (!Audible(battle)) return;
            var (clip,gain) = NextCombat(e,player,listener,Time.realtimeSinceStartupAsDouble,preview);
            if (clip) battle.PlayOneShot(clip,gain);
        }

        internal void StopPreview() => battle.Stop();

        public void Toggle()
        {
            settings.Muted = !settings.Muted;
            settings.Save();
            Play("click");
        }

        bool Audible(AudioSource source) => !Muted && source.volume > 0 && Application.isFocused;

        bool TakeCue(string owner, string cue, double now)
        {
            double cooldown = cue switch
            {
                "hurt" => .16, "hit" => .075, "zone" => 1.3, "bolt" => .068,
                "death" => .19, _ => .04
            };
            // Do not suppress a local cast because another mage used the same spell.
            if (last.TryGetValue((owner,cue), out double at) && now-at < cooldown) return false;
            last[(owner,cue)] = now;
            return true;
        }

        public void Play(string cue)
        {
            var source = IsMenuCue(cue) ? menu : battle;
            if (!Audible(source) || !TakeCue(null,cue,Time.realtimeSinceStartupAsDouble)) return;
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
            source.PlayOneShot(Synthesized(cue));
        }

        AudioClip Synthesized(string cue)
        {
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
            return clip;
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
            if (menu) menu.Stop();
            if (battle) battle.Stop();
            foreach (var clip in clips.Values) Release(clip);
        }

        enum Wave { Sine, Triangle, Noise }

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
                    value = wave == Wave.Triangle ? 1-4*Abs(phase-.5) : Sin(phase*2*PI);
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
                case "cast": // Battle volume slider preview.
                    Tone(0,220,760,.33,.128,Wave.Triangle,.054);
                    Swish(0,540,2550,.36,.31,.073); Chime(.089,880,.062);
                    break;
                case "hit": Swish(0,2020,390,.16,.27,.002); Tone(0,226,73,.2,.23,Wave.Triangle,.003); break;
                case "hurt": Swish(0,1180,105,.32,.48); Tone(0,184,51,.32,.32,Wave.Triangle); Tone(.022,112,52,.25,.2); break;
                case "death": Swish(0,2130,220,.72,.35); Tone(0,434,56,.87,.2,Wave.Triangle); Tone(.035,581,84,.78,.14); break;
                case "zone": Tone(0,134,73,.27,.25,Wave.Triangle); Tone(.165,134,73,.27,.25,Wave.Triangle); break;
                default: throw new ArgumentOutOfRangeException(nameof(cue));
            }
        }
    }
}
