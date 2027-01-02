using System;
using UnityEngine;

namespace Ashenfall.Presentation
{
    public enum Cue
    {
        Cut, Slam, Cyclone, Bash, Thrust, Arrow, Volley, Throw, Trap,
        Fire, Bolt, Spike, Nova, Beam, Sentinel, Leap, Blink, Whirl,
        Impact, Sear, Crack, Zap, Venom, Critical, Parry, Guard, Death, BossDeath,
        Common, Magic, Rare, Legendary, Set, Mythic, Shrine, Equip, Panel, Hurt,
        Sonar, Coins, Ore, CageHum, Shatter, Updraft, Elixir, Lodestone, Crate, PlunderPop,
        BeaconAttune, ArchBank, SalvageCrunch, WorkshopCraft, ClockWarning
    }

    public enum MusicLayer { Sanctuary, ExplorationCombat, Boss }

    public static class ProceduralAudioLibrary
    {
        const int Rate = 22050;
        const float Beat = .75f;
        static readonly float[] sine = SineTable();

        static float[] SineTable()
        {
            var table = new float[4096];
            for (int i = 0; i < table.Length; i++) table[i] = Mathf.Sin(i * Mathf.PI / 2048);
            return table;
        }

        static float Wave(float cycles) => sine[(int)(cycles * 4096) & 4095];

        static AudioClip Clip(string name, float[] data)
        {
            var clip = AudioClip.Create(name,data.Length,1,Rate,false);
            clip.SetData(data,0);
            return clip;
        }

        // Fundamental, end frequency, duration, filtered noise mix, inharmonic partial.
        static (float,float,float,float,float) Voice(Cue cue) => cue switch
        {
            Cue.Cut => (470,74,.27f,.85f,1.4f),
            Cue.Slam => (186,32,.68f,.41f,1.7f),
            Cue.Cyclone => (128,360,.57f,.79f,1.3f),
            Cue.Bash => (263,45,.32f,.49f,3.83f),
            Cue.Thrust => (710,340,.19f,.86f,2.8f),
            Cue.Arrow => (640,166,.33f,.51f,2.1f),
            Cue.Volley => (790,285,.51f,.68f,2.5f),
            Cue.Throw => (477,197,.34f,.68f,3.1f),
            Cue.Trap => (370,110,.48f,.33f,4.7f),
            Cue.Fire => (196,56,.54f,.83f,1.2f),
            Cue.Bolt => (1270,117,.38f,.39f,1.66f),
            Cue.Spike => (1677,837,.41f,.22f,2.62f),
            Cue.Nova => (438,1140,.83f,.47f,2.41f),
            Cue.Beam => (185,293,.72f,.46f,3.03f),
            Cue.Sentinel => (89,155,.88f,.2f,1.46f),
            Cue.Leap => (93,305,.44f,.76f,3),
            Cue.Blink => (363,1450,.4f,.11f,1.51f),
            Cue.Whirl => (630,87,.43f,.81f,2.5f),
            Cue.Impact => (152,47,.21f,.55f,2),
            Cue.Sear => (200,63,.34f,.92f,2),
            Cue.Crack => (1271,624,.25f,.44f,3.01f),
            Cue.Zap => (937,95,.22f,.28f,1.41f),
            Cue.Venom => (338,143,.35f,.37f,1.56f),
            Cue.Critical => (341,48,.44f,.49f,3.9f),
            Cue.Parry => (972,922,.74f,.086f,2.37f),
            Cue.Guard => (324,215,.31f,.27f,4.2f),
            Cue.Death => (172,47,.68f,.51f,1.68f),
            Cue.BossDeath => (110,31,1.92f,.41f,1.53f),
            Cue.Common => (685,682,.18f,.11f,2.67f),
            Cue.Magic => (783,784,.41f,.057f,2.37f),
            Cue.Rare => (988,989,.76f,.03f,2.1f),
            Cue.Legendary => (587,587,1.25f,.02f,3.01f),
            Cue.Set => (740,740,1.27f,.02f,2.5f),
            Cue.Mythic => (440,440,1.72f,.02f,3.49f),
            Cue.Shrine => (220,440,1.5f,.04f,2.5f),
            Cue.Equip => (418,310,.26f,.44f,3),
            Cue.Panel => (548,473,.12f,.1f,1.5f),
            Cue.Hurt => (171,42,.34f,.47f,2.29f),
            Cue.PlunderPop => (657,654,.21f,.02f,4),
            Cue.Sonar => (1130,604,1.26f,.013f,2),
            Cue.Coins => (1480,1390,.43f,.09f,2.76f),
            Cue.Ore => (574,95,.52f,.57f,3.87f),
            Cue.Shatter => (422,43,.94f,.46f,3.12f),
            Cue.Updraft => (168,1160,1.09f,.84f,2.41f),
            Cue.Elixir => (394,1430,.48f,.045f,1.99f),
            Cue.Lodestone => (176,531,1.83f,.036f,1.5f),
            Cue.Crate => (251,41,1.45f,.38f,2.27f),
            _ => (120,68,.37f,.28f,1.44f)
        };

        public static AudioClip Sound(Cue cue)
        {
            if (cue == Cue.CageHum)
            {
                // Whole cycles in a one-second loop, gently beating against the fifth.
                var hum = new float[Rate];
                for (int i = 0; i < hum.Length; i++)
                {
                    float t = i / (float)Rate;
                    hum[i] = (.44f * Wave(88*t) + .22f * Wave(132*t) + .14f * Wave(179*t))
                        * (.73f + .27f * Wave(2*t));
                }
                return Clip(cue.ToString(),hum);
            }
            if (cue >= Cue.BeaconAttune) return Clip(cue.ToString(),HarvestSamples(cue));
            var (start,end,duration,noise,partial) = Voice(cue);
            var data = new float[(int)(duration * Rate)];
            var rng = new System.Random(302 + (int)cue);
            float phase = 0, low = 0;
            for (int i = 0; i < data.Length; i++)
            {
                float t = i / (float)Rate, u = t / duration, tail = 1-u;
                float raw = (float)rng.NextDouble()*2-1;
                low += (raw-low)*Mathf.Clamp(start/1500,.08f,.93f);
                phase += (end + (start-end)*tail*tail)/Rate;
                float tone = Wave(phase)*.65f + Wave(phase*partial)*.29f;
                if (cue is Cue.Bolt or Cue.Zap) tone *= Wave(t*72);
                if (cue is Cue.Cyclone or Cue.Volley or Cue.Whirl) tone *= .57f+.43f*Wave(t*9);
                if (cue is >= Cue.Legendary and <= Cue.Mythic && t>.1f)
                    tone = tone*.53f + .32f*Wave(phase*1.5f) + .15f*Wave(phase*2);
                float attack = Mathf.Min(1,t*(noise>.65f ? 18 : 350));
                float signal = Mathf.Lerp(tone,low*1.67f,noise) + raw*.22f*noise*Mathf.Max(0,1-t*50);
                if (cue == Cue.Hurt)
                {
                    // A short pair of fractures over a saturated low thump.
                    float crack = Mathf.Max(0,1-t*27) + Mathf.Max(0,1-Mathf.Abs(t-.056f)*76);
                    signal = signal*1.6f + raw*crack*.57f;
                }
                if (cue == Cue.PlunderPop)
                {
                    // A marimba bar's upper modes die away faster than its fundamental.
                    signal = .64f*Wave(phase) + (.28f*Wave(phase*4)+.09f*Wave(phase*9.9f)+.1f*raw)*Mathf.Exp(-62*t);
                }
                if (cue == Cue.Updraft) attack *= Mathf.Min(1, t * 3.6f);
                if (cue == Cue.Sonar && t > .31f) signal += Wave(604*(t-.31f))*.45f;
                if (cue == Cue.Coins || cue == Cue.Ore || cue == Cue.Shatter || cue == Cue.Crate)
                {
                    // Short staggered transients above the initial impact.
                    float strike = t * (cue == Cue.Coins ? 19 : 12);
                    float decay = 1 - (strike - (int)strike);
                    float hz = (cue == Cue.Coins ? 1810 : 920) + (int)strike % 4 * 283;
                    signal = signal*.68f + .33f*decay*decay*Wave(t*hz);
                }
                data[i] = Mathf.Clamp(signal*attack*tail*tail,-.94f,.94f);
            }
            return Clip(cue.ToString(),data);
        }

        // Harvest cues are composed from tonal voices rather than the shared noise model, and are
        // normalised to one gentle peak so the director's per-cue gains fully control loudness.
        // Raw mono samples at 22.05 kHz. Exposed so tests can inspect the waveform without an audio device.
        public static float[] HarvestSamples(Cue cue)
        {
            if (cue < Cue.BeaconAttune) throw new ArgumentOutOfRangeException(nameof(cue));
            float length = cue switch
            {
                Cue.BeaconAttune => 1.25f, Cue.ArchBank => 1.6f, Cue.SalvageCrunch => .5f,
                Cue.WorkshopCraft => 1.05f, _ => 1.1f
            };
            var data = new float[(int)(length * Rate)];
            var rng = new System.Random(5100 + (int)cue);
            switch (cue)
            {
                case Cue.BeaconAttune:
                    // A rising crystal triad with a bright octave on top.
                    float[] triad = { 523.25f, 659.25f, 783.99f, 1046.5f };
                    for (int n = 0; n < triad.Length; n++)
                        Bell(data, n * .11f, triad[n], 1f - n * .06f, 3.2f, .24f, 1, 2.0f, 3.01f);
                    break;
                case Cue.ArchBank:
                    // A warm brass chord swelling in two pushes, with a shimmer of coin.
                    float[] chord = { 196f, 293.66f, 392f, 493.88f, 587.33f };
                    for (int n = 0; n < chord.Length; n++)
                    {
                        Brass(data, 0f, chord[n], 1.25f, .12f);
                        Brass(data, .32f, chord[n] * 2, .95f, .045f);
                    }
                    Bell(data, .55f, 1567.98f, 1, 4.5f, .08f, 1, 2.76f, 5.4f);
                    break;
                case Cue.SalvageCrunch:
                    // Crushed metal: gated, low-passed noise bursts over a few dying inharmonic partials.
                    float low = 0;
                    for (int i = 0; i < data.Length; i++)
                    {
                        float t = i / (float)Rate;
                        float gate = Mathf.Max(Mathf.Exp(-34 * t), Mathf.Exp(-40 * Mathf.Abs(t - .075f)) * .8f +
                            Mathf.Exp(-44 * Mathf.Abs(t - .15f)) * .55f);
                        float raw = (float)rng.NextDouble() * 2 - 1;
                        low += (raw - low) * .42f;
                        data[i] += (low * .8f + raw * .18f) * gate * .5f;
                    }
                    Bell(data, 0f, 1840f, 1, 17f, .13f, 1, 1.52f, 2.31f);
                    Bell(data, .05f, 2750f, 1, 19f, .09f, 1, 1.41f, 2.14f);
                    Bell(data, .11f, 3320f, 1, 22f, .07f, 1, 1.33f, 1.91f);
                    break;
                case Cue.WorkshopCraft:
                    // Anvil strike (thud + clang), then a resonant two-note chime.
                    Bell(data, 0f, 172f, 1, 16f, .34f, 1, 1.5f, 2.6f);
                    Bell(data, 0f, 880f, 1, 8.5f, .2f, 1, 2.76f, 5.4f);
                    Bell(data, 0f, 1397f, 1, 11f, .12f, 1, 2.13f, 3.4f);
                    for (int i = 0; i < data.Length / 20; i++)
                        data[i] += ((float)rng.NextDouble() * 2 - 1) * Mathf.Exp(-i / 90f) * .12f;
                    Bell(data, .13f, 1318.51f, 1, 3.1f, .16f, 1, 2.0f, 3.0f);
                    Bell(data, .2f, 1760f, 1, 3.6f, .12f, 1, 2.0f, 3.0f);
                    break;
                default:
                    // Two urgent strikes of a low warning bell.
                    for (int n = 0; n < 2; n++)
                    {
                        Bell(data, n * .34f, 659.25f, 1, 4.3f, .26f, 1, 2.0f, 2.76f);
                        Bell(data, n * .34f, 329.63f, 1, 3.4f, .16f, 1, 2.4f, 4.07f);
                    }
                    break;
            }
            float peak = 0;
            foreach (float sample in data) peak = Mathf.Max(peak, Mathf.Abs(sample));
            float gain = peak > 0 ? .8f / peak : 1;
            int fade = (int)(.012f * Rate);
            for (int i = 0; i < data.Length; i++)
            {
                float edge = Mathf.Min(1, (data.Length - i) / (float)fade);
                data[i] = Mathf.Clamp(data[i] * gain * edge, -.94f, .94f);
            }
            return data;
        }

        // Struck partials: a fundamental with two inharmonic overtones and an exponential tail.
        static void Bell(float[] data, float at, float hz, float level, float decay, float volume,
            float p1, float p2, float p3)
        {
            int start = (int)(at * Rate);
            for (int i = 0; start + i < data.Length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1, t * 900) * Mathf.Exp(-decay * t);
                if (t > .01f && env < .0004f) break;
                float voice = Wave(hz * t * p1) + .38f * Wave(hz * t * p2) * Mathf.Exp(-decay * t) +
                    .18f * Wave(hz * t * p3) * Mathf.Exp(-decay * 1.6f * t);
                data[start + i] += voice * env * volume * level;
            }
        }

        // A soft brass note: a few harmonics, slow attack, gentle vibrato, and a release.
        static void Brass(float[] data, float at, float hz, float seconds, float volume)
        {
            int start = (int)(at * Rate), length = (int)(seconds * Rate);
            for (int i = 0; i < length && start + i < data.Length; i++)
            {
                float t = i / (float)Rate, u = i / (float)length;
                float p = hz * t + .004f * Wave(5.2f * t) * u;
                float env = Mathf.Min(1, t * 22) * (1 - u) * (1 - u * .4f);
                float voice = Wave(p) + .5f * Wave(p * 2) + .33f * Wave(p * 3) + .2f * Wave(p * 4) + .1f * Wave(p * 5);
                data[start + i] += voice * env * volume;
            }
        }

        // Three phase-aligned eight-bar loops. A shared harmonic rhythm permits
        // continuous transitions without seeking or restarting on state changes.
        public static AudioClip Music(MusicLayer layer)
        {
            var data = new float[Rate*24];
            int[] roots = { 38, 38, 41, 36, 34, 34, 33, 36 };
            int[] bells = { 76, 69, 72, 67, 77, 76, 70, 64 };
            for (int bar = 0; bar < roots.Length; bar++)
            {
                int root = roots[bar];
                int b = 4 * bar;
                Note(data,b,5.4f,root,.143f,false);
                Note(data,b+.52f,4.8f,root+7,.088f,false);
                switch (layer)
                {
                    case MusicLayer.Sanctuary:
                        Note(data,b+1.5f,5.7f,root+19,.061f,false);
                        Note(data,b+.5f,3.3f,bells[bar],.124f,true);
                        if (bar%2==1) Note(data,b+2.75f,2.88f,bells[bar]-7,.085f,true);
                        break;
                    case MusicLayer.ExplorationCombat:
                        Note(data,b,4.5f,root+14,.066f,false);
                        Note(data,b+1.5f,2.5f,bells[bar]-12,.09f,true);
                        Drum(data,b,.29f);
                        Drum(data,b+2.5f,.19f);
                        break;
                    case MusicLayer.Boss:
                        Note(data,b,4.2f,root+13,.091f,false);
                        for (int i=0;i<8;i++)
                            Note(data,b+i*.5f,.78f,root+(i%3==0?12:19),.12f,true);
                        Drum(data,b,.41f);
                        Drum(data,b+1.5f,.29f);
                        Drum(data,b+2,.36f);
                        Drum(data,b+3.25f,.19f);
                        break;
                }
            }
            return Clip(layer.ToString(),data);
        }

        static void Note(float[] data,float beat,float beats,int midi,float volume,bool pluck)
        {
            float frequency = 440*Mathf.Pow(2,(midi-69)/12f);
            int start = (int)(beat*Beat*Rate), length = (int)(beats*Beat*Rate);
            for (int i=0;i<length;i++)
            {
                float t = i/(float)Rate, p = t*frequency, u = i/(float)length;
                float shape = pluck ? Mathf.Min(1,t*125)*(1-u)*(1-u) : Wave(.5f*u);
                float voice = pluck ? Wave(p)+.28f*Wave(2.012f*p)*(1-u) :
                    .58f*Wave(p)+.41f*Wave(p*1.006f)+.19f*Wave(p*2);
                data[(start+i)%data.Length] += volume*shape*voice;
            }
        }

        static void Drum(float[] data,float beat,float volume)
        {
            int start = (int)(beat*Beat*Rate);
            float p = 0;
            for (int i=0;i<Rate/2;i++)
            {
                float t = i/(float)Rate, decay = 1-2*t;
                p += (57+117*Mathf.Max(0,1-t*18))/Rate;
                data[(start+i)%data.Length] += volume*Wave(p)*decay*decay;
            }
        }
    }
}
