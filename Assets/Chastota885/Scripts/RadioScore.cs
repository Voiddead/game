using UnityEngine;

namespace Chastota885
{
    /// <summary>Три синхронные дорожки. При настройке станции фон отступает за речь.</summary>
    internal sealed class RadioScore
    {
        private readonly GameObject owner;
        private readonly AudioSource theme;
        private readonly AudioSource room;
        private readonly AudioSource pulse;
        private readonly AudioSource dread;
        private readonly AudioLowPassFilter filter;
        private string current;

        public RadioScore(GameObject owner, bool isMenu)
        {
            this.owner = owner;
            theme = Channel("Тема", null);
            if (isMenu) { SetTheme("menu"); return; }
            room = Channel("Комната", "room");
            pulse = Channel("Пульс", "pulse");
            dread = Channel("Тревога", "dread");
            filter = room.gameObject.AddComponent<AudioLowPassFilter>();
            double start = AudioSettings.dspTime + .12;
            foreach (var source in new[] {room, pulse, dread})
                if (source.clip) source.PlayScheduled(start);
        }

        private AudioSource Channel(string title, string clip)
        {
            var child = new GameObject(title);
            child.transform.SetParent(owner.transform, false);
            var source = child.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = true;
            source.volume = 0;
            if (clip != null) source.clip = Resources.Load<AudioClip>("Score/" + clip);
            return source;
        }

        private void SetTheme(string name)
        {
            if (current == name) return;
            current = name;
            theme.Stop();
            theme.volume = 0;
            theme.clip = name == null ? null : Resources.Load<AudioClip>("Score/" + name);
            if (theme.clip) theme.Play();
        }

        private static void Fade(AudioSource track, float target)
        {
            track.volume = Mathf.MoveTowards(track.volume, target, Time.unscaledDeltaTime * .42f);
        }

        public void Mix(GameManager game, float volume, bool speech, bool night)
        {
            if (room == null) { Fade(theme, volume * .50f); return; }
            if (game == null || game.State == null) return;
            SetTheme(game.Ending?.id);
            float fear = game.State.Paranoia / 100f;
            float amount = current != null ? 0 : volume * (night ? .12f : speech ? .25f : 1f);
            filter.cutoffFrequency = Mathf.Lerp(960, 310, fear);
            Fade(room, amount * Mathf.Lerp(.27f,.12f,fear));
            Fade(pulse, amount * .24f * Mathf.InverseLerp(.2f,.85f,fear));
            Fade(dread, amount * .34f * Mathf.InverseLerp(.52f,1f,fear));
            Fade(theme, current == null ? 0 : volume * .58f);
        }
    }
}
