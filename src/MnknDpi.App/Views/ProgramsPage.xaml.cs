using System.Collections.Specialized;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using MnknDpi.App.Infrastructure;
using MnknDpi.App.ViewModels;

namespace MnknDpi.App.Views;

public partial class ProgramsPage : UserControl
{
    public ProgramsPage() => InitializeComponent();

    private async void OnBrowse(object sender, RoutedEventArgs e)
    {
        // Shortcuts are kept as they are, because they survive updates of the program.
        var dialog = new Microsoft.Win32.OpenFileDialog { DereferenceLinks = false, Filter = Texts.Get("Programs.FileType") + "|*.exe;*.lnk" };
        if (dialog.ShowDialog(Window.GetWindow(this)) == true)
            await ((ProgramsViewModel)DataContext).AddFileAsync(dialog.FileName);
    }
}

/// <summary>Tells screen readers when the entries change, which an ordinary ItemsControl does not.</summary>
public sealed class EntryList : ItemsControl
{
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

    protected override void OnItemsChanged(NotifyCollectionChangedEventArgs e)
    {
        base.OnItemsChanged(e);
        UIElementAutomationPeer.FromElement(this)?.InvalidatePeer();
    }
}
