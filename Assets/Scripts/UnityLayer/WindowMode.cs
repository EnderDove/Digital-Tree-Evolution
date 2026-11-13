using UnityEngine;

namespace DigitalTrees.View
{
    /// Полноэкранный режим. Старт всегда FullScreenWindow; переключение: окно размером 3/4 экрана
    /// (или последний оконный размер этой сессии) ↔ FullScreenWindow.
    /// В Editor Game view не работает: Toggle пишет в Console и ничего не делает.
    public static class WindowMode
    {
        public const float WindowedShare = 0.75f;
#if UNITY_EDITOR
        public const string Hint = "Полный экран / окно (F11). В Editor не работает, только в билде";
#else
        public const string Hint = "Полный экран / окно 3/4 экрана (F11)";
#endif
        static int winW, winH;      // последний оконный размер (на сессию); 0 = ещё не запоминали

        public static bool IsFullscreen { get { return Screen.fullScreenMode != FullScreenMode.Windowed; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Init()
        {
            winW = winH = 0;
#if !UNITY_EDITOR
            if (!IsFullscreen) GoFullscreen();      // Unity мог восстановить оконный режим из прошлого запуска
#endif
        }

        /// true, если переключение выполнено (в Editor всегда false).
        public static bool Toggle()
        {
#if UNITY_EDITOR
            Debug.Log("WindowMode: переключение полного экрана работает только в билде.");
            return false;
#else
            if (IsFullscreen) GoWindowed();
            else { winW = Screen.width; winH = Screen.height; GoFullscreen(); }
            return true;
#endif
        }

        static void GoFullscreen()
        {
            Resolution r = Screen.currentResolution;
            Screen.SetResolution(r.width, r.height, FullScreenMode.FullScreenWindow);
        }

        static void GoWindowed()
        {
            Resolution r = Screen.currentResolution;
            int w = winW > 0 ? winW : Mathf.RoundToInt(r.width * WindowedShare);
            int h = winH > 0 ? winH : Mathf.RoundToInt(r.height * WindowedShare);
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }
    }
}