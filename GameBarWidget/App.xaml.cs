using Microsoft.Gaming.XboxGameBar;
using Windows.ApplicationModel.Activation;
using Windows.UI.Xaml;
using Windows.UI.Xaml.Controls;

namespace YouTubeMusic.GameBarWidget
{
    sealed partial class App : Application
    {
        private XboxGameBarWidget _widget;

        public App()
        {
            InitializeComponent();
            RequiresPointerMode = ApplicationRequiresPointerMode.WhenRequested;
        }

        protected override void OnActivated(IActivatedEventArgs args)
        {
            if (args is XboxGameBarWidgetActivatedEventArgs widgetArgs)
            {
                if (widgetArgs.IsLaunchActivation)
                {
                    var frame = new Frame();
                    frame.NavigationFailed += (_, eventArgs) =>
                    {
                        throw eventArgs.Exception;
                    };

                    Window.Current.Content = frame;
                    _widget = new XboxGameBarWidget(
                        widgetArgs,
                        Window.Current.CoreWindow,
                        frame);
                    frame.Navigate(typeof(MainPage), _widget);
                }

                Window.Current.Activate();
                return;
            }

            base.OnActivated(args);
        }

        protected override void OnLaunched(LaunchActivatedEventArgs e)
        {
            if (Window.Current.Content == null)
            {
                var frame = new Frame();
                frame.Navigate(typeof(MainPage));
                Window.Current.Content = frame;
            }

            Window.Current.Activate();
        }
    }
}
