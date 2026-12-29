using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace MnknDpi.App.Infrastructure;

public abstract class Observable : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Raise([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));

    /// <summary>Tells the UI to read every property again.</summary>
    protected void RaiseAll() => Raise(string.Empty);

    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        Raise(name);
        return true;
    }
}

public sealed class Command(Action<object?> execute, Func<bool>? canExecute = null) : ICommand
{
    public Command(Action execute, Func<bool>? canExecute = null) : this(_ => execute(), canExecute) { }

    private static event EventHandler? AvailabilityChanged;

    public event EventHandler? CanExecuteChanged
    {
        add => AvailabilityChanged += value;
        remove => AvailabilityChanged -= value;
    }

    /// <summary>Makes every button ask again whether its command is available.</summary>
    public static void Refresh() => AvailabilityChanged?.Invoke(null, EventArgs.Empty);

    public bool CanExecute(object? parameter) => canExecute?.Invoke() ?? true;
    public void Execute(object? parameter) => execute(parameter);
}

/// <summary>A translated entry of a list the user picks from.</summary>
public sealed class Choice<T> : Observable
{
    private readonly string _titleKey;
    private readonly string? _detailKey;

    public Choice(T value, string titleKey, string? detailKey = null)
    {
        Value = value;
        _titleKey = titleKey;
        _detailKey = detailKey;
        Texts.Changed += RaiseAll;
    }

    public T Value { get; }
    public string Title => Texts.Get(_titleKey);
    public string Detail => _detailKey is null ? "" : Texts.Get(_detailKey);
    public override string ToString() => Title;
}
