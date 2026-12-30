using System;
using Windows.Gaming.Input;
using Windows.UI.Xaml;

namespace YouTubeMusic.GameBarWidget
{
    partial class MainPage
    {
        private DispatcherTimer _selectTimer;
        private bool _selectAntes;

        private void IniciarSelect()
        {
            if (_selectTimer != null) return;

            _selectTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            _selectTimer.Tick += (s, e) =>
            {
                bool ahora = false;
                foreach (var mando in Gamepad.Gamepads)
                    ahora |= mando.GetCurrentReading().Buttons.HasFlag(GamepadButtons.LeftThumbstick);

                // Actúa solo al pulsar, no mientras se mantiene
                bool recienPulsado = ahora && !_selectAntes;
                _selectAntes = ahora;

                if (recienPulsado) SafeToggleCompactMode();
            };
            _selectTimer.Start();
        }
    }
}
