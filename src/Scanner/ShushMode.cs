using System.Windows;

namespace Shushit
{
    /// <summary>Shush mode on the home page: one button that turns the mic, camera and location off for every app. Not part of the Store version.</summary>
    sealed partial class MainWindow
    {
        FrameworkElement ShushCard()
        {
            return Card("Shush mode", null, Text("Turns your mic, camera and location off for every app.", M, "Quiet"));
        }
    }
}