using System.Windows;
using System.Windows.Data;
using ThinkerExam.Helpers;
using ThinkerExam.Models;
using ThinkerExam.Services;

namespace ThinkerExam.Views;

public partial class ExamWindow : Window
{
    private readonly ProcessMonitor _monitor;

    public ExamWindow()
    {
        InitializeComponent();
        _monitor = new ProcessMonitor(App.Config, App.State);

        ExamNameLabel.Text = App.Config.ExamName;
        ActivityList.ItemsSource = App.State.ActivityLog;

        EnterKioskMode();
        App.State.Phase = Phase.Active;
        App.State.AddLog("Exam started.");
    }

    private void EnterKioskMode()
    {
        KioskMode.SetTaskbarVisibility(false);
        KioskMode.InstallKeyboardHook();
        KioskMode.DisableTaskManager(true);
        _monitor.Start();
    }

    private void ExitKioskMode()
    {
        _monitor.Stop();
        KioskMode.UninstallKeyboardHook();
        KioskMode.SetTaskbarVisibility(true);
        KioskMode.DisableTaskManager(false);
        App.State.Phase = Phase.Setup;
    }

    private void EndExam_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new ExitDialog { Owner = this };
        if (dialog.ShowDialog() == true)
        {
            App.State.AddLog("Exam ended by instructor.");
            ExitKioskMode();
            var setup = new SetupWindow();
            setup.Show();
            Close();
        }
    }

    private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        // Prevent accidental close while exam is active
        if (App.State.IsActive)
            e.Cancel = true;
    }
}
