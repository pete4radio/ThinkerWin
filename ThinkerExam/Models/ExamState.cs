using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace ThinkerExam.Models;

public enum Phase { Setup, Active }

public class ExamState : INotifyPropertyChanged
{
    private Phase _phase = Phase.Setup;
    private string _examName = "";

    public Phase Phase
    {
        get => _phase;
        set { _phase = value; OnPropertyChanged(); OnPropertyChanged(nameof(IsActive)); }
    }

    public bool IsActive => _phase == Phase.Active;

    public string ExamName
    {
        get => _examName;
        set { _examName = value; OnPropertyChanged(); }
    }

    // Capped at 500 entries
    public ObservableCollection<string> ActivityLog { get; } = new();

    public void AddLog(string entry)
    {
        var timestamped = $"[{DateTime.Now:HH:mm:ss}] {entry}";
        App.Current.Dispatcher.Invoke(() =>
        {
            ActivityLog.Insert(0, timestamped);
            while (ActivityLog.Count > 500)
                ActivityLog.RemoveAt(ActivityLog.Count - 1);
        });
    }

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
