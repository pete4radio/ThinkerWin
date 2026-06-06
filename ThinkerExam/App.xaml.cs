using System.Windows;
using ThinkerExam.Models;

namespace ThinkerExam;

public partial class App : Application
{
    public static ExamConfig Config { get; private set; } = null!;
    public static ExamState State { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        Config = ExamConfig.Load();
        State = new ExamState { ExamName = Config.ExamName };
    }
}
