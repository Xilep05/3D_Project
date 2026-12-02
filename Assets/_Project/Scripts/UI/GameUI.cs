using System;

namespace GardenWise
{
    // links the input (keyboard now, controllers later) to the overlay menus without them knowing each other
    public static class GameUI
    {
        public static event Action PauseRequested;
        public static event Action GuideRequested;
        public static event Action HintsRequested;

        // true while the pause menu, the options or the garden guide covers the game: the player does not move
        public static bool IsMenuOpen { get; private set; }

        private static int openMenus;

        public static void RequestPause() { PauseRequested?.Invoke(); }
        public static void RequestGuide() { GuideRequested?.Invoke(); }
        public static void RequestHints() { HintsRequested?.Invoke(); }

        public static void MenuOpened()
        {
            openMenus++;
            IsMenuOpen = true;
        }

        public static void MenuClosed()
        {
            openMenus = Math.Max(0, openMenus - 1);
            IsMenuOpen = openMenus > 0;
        }
    }
}
