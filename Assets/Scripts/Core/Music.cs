using UnityEngine;

namespace MiniParty
{
    /// <summary>
    /// Looping background music from the theme. Full volume in the lobby / intro / podium, ducked while a minigame is
    /// played (muted for games that play their own music, like the rhythm game). Safe to call when the clip is missing.
    /// </summary>
    public class Music : MonoBehaviour
    {
        const float BaseVolume = 0.4f;
        static Music instance;
        AudioSource src;
        float level = 1f;

        static Music Get()
        {
            if (instance != null) return instance;
            var clip = UiTheme.Current ? UiTheme.Current.bgm : null;
            if (clip == null) return null;
            var go = new GameObject("Music");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<Music>();
            instance.src = go.AddComponent<AudioSource>();
            instance.src.clip = clip;
            instance.src.loop = true;
            instance.src.playOnAwake = false;
            instance.src.volume = 0f;
            return instance;
        }

        /// <summary>Starts the loop (if not already playing) and fades to the given level (0..1).</summary>
        public static void Play(float level = 1f)
        {
            var m = Get();
            if (m == null) return;
            if (!m.src.isPlaying) m.src.Play();
            m.level = level;
        }

        /// <summary>Fades the music to a level (0 = silent, 1 = normal) without stopping it.</summary>
        public static void SetLevel(float level)
        {
            var m = Get();
            if (m != null) m.level = level;
        }

        void Update()
        {
            src.volume = Mathf.MoveTowards(src.volume, BaseVolume * level, BaseVolume * Time.unscaledDeltaTime * 1.5f);
        }
    }
}
