using System.Windows;
using FrameTrace.App.Infrastructure;
using FrameTrace.App.Localization;

namespace FrameTrace.App.ViewModels;

public abstract class ViewModelBase : ObservableObject
{
    protected ViewModelBase()
    {
        Loc.Instance.LanguageChanged += OnLanguageChanged;
    }

    private void OnLanguageChanged()
    {
        RefreshLocalization();
        RaiseAll();
    }

    protected virtual void RefreshLocalization() { }

    public virtual void OnNavigatedTo() { }

    protected static void OnUi(Action action)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess()) action();
        else dispatcher.BeginInvoke(action);
    }
}
