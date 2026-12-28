using System;
using System.Collections.Generic;
using NeedleInAHaystack;
using UnityEngine;

// Original deterministic synthesis. No external recordings or instrument samples.
internal static class RecoveryGiftSound
{
    private const int Rate = 24000;
    internal static readonly string[] SahurMelodyCues =
        { "sahur-do", "sahur-re", "sahur-mi", "sahur-sol", "sahur-la", "sahur-high-do", "sahur-low-do" };
    static readonly double[] SahurMelodyPitch = { 523.251, 587.330, 659.255, 783.991, 880, 1046.502, 261.626 };
    private static readonly Dictionary<string, AudioClip> Clips = new Dictionary<string, AudioClip>();
    private static readonly Dictionary<string, float> LastPlayed = new Dictionary<string, float>();
    private static readonly List<AudioSource> Voices = new List<AudioSource>();
    private static AudioSource airstrikeMusic;

    internal static AudioClip Clip(string cue)
    {
        if (Clips.TryGetValue(cue, out var clip) && clip) return clip;
        int note = Array.IndexOf(SahurMelodyCues,cue);
        if (note >= 0) return StoreSynthesized(cue,SynthesizeSahurNote(note));
        if(cue=="sahur-knocks" || cue=="croc-entrance" || cue=="shark-entrance"){
            var file=System.IO.Path.Combine(GiftCastArt.Folder,cue=="shark-entrance"?"Shark-intro.pcm":cue=="croc-entrance"?"Croc-intro.pcm":"Sahur-intro.pcm");
            if(System.IO.File.Exists(file)){
                var pcm=System.IO.File.ReadAllBytes(file);
                if(pcm.Length>=2 && pcm.Length%2==0){
                    var chant=new float[pcm.Length/2];
                    for(int i=0;i<chant.Length;i++) chant[i]=(short)(pcm[i*2]|pcm[i*2+1]<<8)/32768f;
                    clip=AudioClip.Create(cue=="shark-entrance"?"Tralalero Tralala entrance":cue=="croc-entrance"?"Crocodilo entrance":"Sahur entrance",chant.Length,1,Rate,false);
                    clip.SetData(chant,0); Clips[cue]=clip; RecoveryAudio.RegisterGenerated(clip);
                    return clip;
                }
            }
        }
        if(cue=="croc-entrance" || cue=="shark-entrance")return null;
        return StoreSynthesized(cue, Synthesize(cue));
    }

    internal static System.Collections.IEnumerator PrepareBurstSounds()
    {
        foreach (string cue in new[] { "meteor-air", "airdrop-engine", "airdrop-land", "courier-whistle", "flame", "vacuum" })
        {
            if (Clips.TryGetValue(cue, out var existing) && existing) continue;
            var job = System.Threading.Tasks.Task.Run(() => Synthesize(cue));
            while (!job.IsCompleted) yield return null;
            if (job.IsFaulted) { Debug.LogException(job.Exception); continue; }
            if (!Clips.TryGetValue(cue, out existing) || !existing) StoreSynthesized(cue, job.Result);
        }
    }

    static float[] Synthesize(string cue)
    {
        var recipe = Recipes[cue];
        var random = new System.Random(recipe.Seed);
        var samples = new float[(int)(Rate * recipe.Seconds)];
        double slow = 0, fast = 0, phase = 0;
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i / Rate;
            double u = t / recipe.Seconds;
            double white = random.NextDouble() * 2 - 1;
            slow += (white - slow) * .032;
            fast += (white - fast) * .22;
            double fade = Math.Min(1, Math.Min(t / .018, (recipe.Seconds - t) / .12));
            if (cue == "engrave")
            {
                samples[i] = (float)(fade * (.85*fast + .22*white) * (1+.17*Math.Sin(2.5*t)));
                continue;
            }
            double pulse = .58 + .42 * Math.Cos(t * recipe.Pulse * Math.PI * 2);
            double burst = recipe.Pulse == 0 ? Math.Exp(-2.7 * u) : pulse;
            phase += 2 * Math.PI * recipe.Pitch * (1 + recipe.Sweep * u) / Rate;
            double body = Math.Sin(phase) + .24 * Math.Sin(phase * 2.01) + .10 * Math.Sin(phase * 3.03);
            double sample = burst * (recipe.Tone * body + recipe.Noise * (1.6 * slow + .5 * (fast - slow)));
            if(cue=="sahur-knocks") sample=t<.45 ? Math.Exp(-(t%.15)*30)*(.55*Math.Sin(t*990)+.26*Math.Sin(t*1710)+.09*white):0;
            if (cue=="sahur-charge") sample=(.17*body + .61*fast) * Math.Pow(u,.7) * (.85+.15*Math.Sin(30*t));
            if(cue=="flame") sample=(1.9*slow+.52*fast+.12*white)*(1+.17*Math.Sin(2.5*t));
            if (recipe.Score)
            {
                double beat = t % .75;
                double chord = (int)(t / 3) % 2 == 0 ? 1 : .8909;
                sample = .105 * Math.Sin(t * recipe.Pitch * chord * 2 * Math.PI) * (.6 + .4 * Math.Sin(u * Math.PI))
                    + .043 * Math.Sin(t * recipe.Pitch * 1.4983 * chord * 2 * Math.PI)
                    + .09 * Math.Sin(phase * .63) * Math.Exp(-beat * 11) * Math.Min(1, beat * 55);
            }
            if (cue == "spotlight-reveal")
            {
                double boom = Math.Sin(2 * Math.PI * (69*t + 11*(1-Math.Exp(-12*t)))) * Math.Exp(-4.8*t);
                double strike = (.65*Math.Sin(2*Math.PI*410*t) + fast) * Math.Exp(-13*t);
                sample = sample*1.4 + .48*boom + .27*strike;
            }
            float headroom = cue is "bomb-impact" or "meteor-hit" or "haystack-impact" ? .42f : 1f;
            samples[i] = (float)(fade * sample) * headroom;
        }
        return samples;
    }

    static AudioClip StoreSynthesized(string cue, float[] samples)
    {
        var clip = AudioClip.Create("Gift cue / " + cue, samples.Length, 1, Rate, false);
        clip.SetData(samples, 0);
        Clips[cue] = clip;
        RecoveryAudio.RegisterGenerated(clip);
        return clip;
    }

    internal static AudioSource Play(string cue, Vector3 position, Transform follow = null, float volume = .7f)
    {
        if (!RecoveryArt.Ready) return null;
        float now = Time.time;
        float spacing = cue == "airdrop-land" ? .46f : cue == "hot-potato-combo-drum" ? .035f : .16f;
        if (LastPlayed.TryGetValue(cue, out var last) && now >= last && now - last < spacing) return null;
        LastPlayed[cue] = now;
        Voices.RemoveAll(source => !source || !source.isPlaying);
        int priority = cue is "yeet-muzzle" or "jail-close" or "jail-open" or "meteor-hit" or "haystack-impact" ? 48 :
            cue is "blower" or "vacuum" or "rover" or "hay-rain" or "clone-work" ? 180 : 112;
        if (Voices.Count >= 12)
        {
            int replace = Voices.FindIndex(source => source.priority > priority);
            if (replace < 0) return null;
            var previous = Voices[replace];
            Voices.RemoveAt(replace);
            previous.Stop();
            UnityEngine.Object.Destroy(previous.gameObject);
        }

        var clip = Clip(cue);
        if(!clip)return null;
        var audio = PlayClip(clip, position, follow, volume, priority, cue=="croc-entrance");
        Voices.Add(audio);
        Debug.Log("[GiftSound] " + cue);
        return audio;
    }

    internal static float StartShark(Vector3 point)
    {
        var clip = Clip("shark-entrance");
        if (!clip) return 0f;
        PlayClip(clip, point, null, .85f, 48, true);
        return clip.length;
    }

    static AudioSource sahurIntro, sahurImpact;
    static void StopSahurSource(AudioSource source)
    {
        if (!source) return;
        source.Stop();
        UnityEngine.Object.Destroy(source.gameObject);
    }

    internal static void StartSahur(Vector3 point,float volume = .85f)
    {
        if (volume <= 0f)
        {
            StopSahurSource(sahurIntro);
            StopSahurSource(sahurImpact);
            sahurIntro = null;
            sahurImpact = null;
            return;
        }
        bool playingIntro = sahurIntro && sahurIntro.isPlaying;
        StopSahurSource(sahurImpact);
        if (!playingIntro) sahurIntro = PlayClip(Clip("sahur-knocks"), point, null, volume, 48, true);
    }

    static float[] SynthesizeSahurNote(int note)
    {
        bool final = note == SahurMelodyPitch.Length-1;
        var samples = new float[(int)(Rate*(final ? .58f : .24f))];
        double pitch = SahurMelodyPitch[note];
        for (int i = 0; i < samples.Length; i++)
        {
            double t = (double)i/Rate;
            double phase = 2*Math.PI*pitch*t;
            double wood = .75*Math.Sin(phase)*Math.Exp(-14*t)
                + .21*Math.Sin(phase*3.99)*Math.Exp(-44*t);
            double drum = final ? .66*Math.Sin(2*Math.PI*(51*t + 3.2*(1-Math.Exp(-19*t))))*Math.Exp(-9*t) : 0;
            double envelope = Math.Min(1,Math.Min(i/(Rate*.003),(samples.Length-i)/(Rate*.025)));
            samples[i] = (float)(envelope*(wood+drum)*.71);
        }
        return samples;
    }

    internal static void SahurMelodyNote(int note,Vector3 point)
    {
        if (RecoveryArt.Ready)
            PlayClip(Clip(SahurMelodyCues[note]),point,null,1f,48,true);
    }

    internal static double StartSahurDrum(Transform host,float lead)
    {
        const string cue = "sahur-rock-fill";
        if (!Clips.TryGetValue(cue,out var clip) || !clip)
        {
            string file = System.IO.Path.Combine(GiftCastArt.Folder,"Sahur-rock-fill.pcm");
            if (!System.IO.File.Exists(file)) return double.NaN;
            byte[] bytes = System.IO.File.ReadAllBytes(file);
            if (bytes.Length < 4 || bytes.Length%4 != 0) return double.NaN;
            var samples = new float[bytes.Length/2];
            for (int i = 0; i < samples.Length; i++)
                samples[i] = (short)(bytes[i*2] | bytes[i*2+1]<<8)/32768f;
            clip = AudioClip.Create(cue,samples.Length/2,2,Rate,false);
            clip.SetData(samples,0);
            Clips[cue] = clip;
            RecoveryAudio.RegisterGenerated(clip);
        }
        var audio = host.gameObject.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.spatialBlend = 0f;
        audio.priority = 40;
        audio.clip = clip;
        audio.volume = GameplaySfxPlayback.ResolveSfxVolume(.90f);
        double start = AudioSettings.dspTime + lead;
        audio.PlayScheduled(start);
        return start;
    }

    internal static void SahurImpact(Vector3 point,float volume = .7f)
    {
        if (RecoveryArt.Ready) sahurImpact = PlayClip(Clip("courier-impact"),point,null,volume,112,false);
    }

    internal static void TankSound(AudioClip sample,bool hit,Vector3 at){PlayClip(sample ? sample : Clip(hit ? "tank-impact" : "tank-fire"),at,null,1f,16,true);} static AudioSource PlayClip(AudioClip clip, Vector3 position, Transform follow, float volume, int priority, bool global)
    {
        var node = new GameObject(clip.name);
        node.transform.position = position;
        if (follow) node.transform.SetParent(follow, true);
        var audio = node.AddComponent<AudioSource>();
        audio.playOnAwake = false;
        audio.priority = priority;
        audio.clip = clip;
        audio.spatialBlend = global ? 0f : .82f;
        audio.minDistance = 5;
        audio.maxDistance = 95;
        audio.rolloffMode = AudioRolloffMode.Logarithmic;
        audio.dopplerLevel = 0;
        audio.volume = GameplaySfxPlayback.ResolveSfxVolume(volume);
        audio.Play();
        RecoveryLiveGiftAudioCheck.Observe(clip, clip);
        UnityEngine.Object.Destroy(node, clip.length + .2f);
        return audio;
    }

    internal static bool IsShared(AudioClip clip) => Clips.ContainsValue(clip);

    internal static void SetAirstrikeMusic(AudioSource source) => airstrikeMusic = source;
    internal static float TornadoMix => airstrikeMusic && airstrikeMusic.isPlaying && airstrikeMusic.volume > .01f ? 0 : 1;

    private readonly struct Recipe
    {
        internal readonly double Seconds, Pitch, Sweep, Tone, Noise, Pulse;
        internal readonly int Seed;
        internal readonly bool Score;

        internal Recipe(double seconds, double pitch, double sweep, double tone, double noise, double pulse, int seed, bool score = false)
        {
            Seconds = seconds; Pitch = pitch; Sweep = sweep; Tone = tone;
            Noise = noise; Pulse = pulse; Seed = seed; Score = score;
        }
    }

    private static readonly Dictionary<string, Recipe> Recipes = new Dictionary<string, Recipe>
    {
        ["weather-thunder"] = new Recipe(2.4, 49, -.38, .13, .83, 0, 302),
        ["sahur-charge"] = new Recipe(.97,164,2.3,.22,.39,0,212),
        ["sahur-knocks"] = new Recipe(.55,155,-.2,.36,.14,0,81),
        ["haystack-air"] = new Recipe(.55, 90, -.6, .09, .47, 2, 93),
        ["haystack-impact"] = new Recipe(.86, 68, -.63, .24, .44, 0, 11),
        ["rapid-sweep"] = new Recipe(.32, 380, -.48, .02, .52, 7, 12),
        ["hot-potato-combo-drum"] = new Recipe(.13, 142, -.55, .42, .28, 0, 192),
        ["bomb-fuse"] = new Recipe(1.8, 412, -.07, .014, .41, 18, 13),
        ["bomb-ignition"] = new Recipe(.27, 950, -.61, .055, .53, 0, 14),
        ["bomb-impact"] = new Recipe(1.1, 69, -.49, .30, .33, 0, 15),
        ["courier-whistle"] = new Recipe(.55, 961, .19, .17, .027, 4, 16),
        ["tank-impact"] = new Recipe(1.2,68,-.65,.55,.94,0,89), ["tank-fire"] = new Recipe(.7,95,-.8,.72,.90,0,87), ["courier-impact"] = new Recipe(.46, 115, -.57, .17, .38, 0, 17),
        ["bee-flight"] = new Recipe(3.2, 188, .22, .11, .15, 7.1, 18),
        ["bee-sting"] = new Recipe(.24, 1020, -.61, .09, .17, 0, 19),
        ["blower"] = new Recipe(5, 129, .16, .12, .40, 6, 20),
        ["vacuum"] = new Recipe(5, 251, .10, .11, .28, 15, 21),
        ["vacuum-grass"] = new Recipe(.31, 413, .25, .025, .31, 11, 22),
        ["yeet-muzzle"] = new Recipe(.69, 92, -.68, .34, .43, 0, 23),
        ["yeet-rush"] = new Recipe(1.05, 221, -.26, .05, .35, 2.4, 24),
        ["rover"] = new Recipe(4, 91, .08, .15, .22, 5.1, 25),
        ["jail-close"] = new Recipe(.70, 297, -.21, .17, .30, 5, 26),
        ["jail-open"] = new Recipe(.58, 260, .38, .13, .16, 7, 27),
        ["airdrop-engine"] = new Recipe(8, 107, -.08, .14, .27, 9, 28),
        ["airdrop-land"] = new Recipe(.66, 109, -.40, .13, .39, 4, 29),
        ["flame"] = new Recipe(10, 67, .12, .09, .37, 8.3, 30),
        ["pig-hooves"] = new Recipe(2.2, 154, -.10, .15, .33, 6, 31),
        ["pig-tackle"] = new Recipe(.45, 103, -.38, .23, .34, 0, 32),
        ["clone-pop"] = new Recipe(.16, 520, .02, .04, -.72, 0, 39),
        ["clone-work"] = new Recipe(9.6, 151, .05, .076, .3, 5.3, 33),
        ["hay-rain"] = new Recipe(6, 420, -.23, .021, .45, 19.4, 34),
        ["engrave"] = new Recipe(2, 434, .27, .047, .36, 11.1, 35),
        ["engrave-end"] = new Recipe(.89, 262, .02, .1, .03, 0, 36, true),
        ["tornado-score"] = new Recipe(12, 73.4, -.05, 0, 0, 0, 37, true),
        ["meteor-air"] = new Recipe(1.9, 214, .60, .10, .40, 3.5, 38),
        ["meteor-hit"] = new Recipe(1.45, 55, -.60, .33, .45, 0, 39),
        ["airstrike-score"] = new Recipe(12, 98, .05, 0, 0, 0, 40, true),
        ["airstrike-siren"] = new Recipe(3.0, 398, .72, .12, .065, 1.3, 41),
        ["airstrike-fall"] = new Recipe(1.6, 380, -.64, .095, .26, 3.7, 42),
        ["spotlight-rise"] = new Recipe(2.3, 196, .25, 0, 0, 0, 43, true),
        ["spotlight-reveal"] = new Recipe(2.7, 261.63, .02, 0, 0, 0, 44, true),
    };
}
