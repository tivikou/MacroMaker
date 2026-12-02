using System.Windows;

namespace MacroMaker;

public partial class App : Application
{
    public App()
    {
        // Une erreur inattendue affiche un message au lieu de fermer brutalement l'application.
        DispatcherUnhandledException += (_, e) =>
        {
            MessageBox.Show(e.Exception.Message, "Erreur inattendue", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true;
        };
    }
}
