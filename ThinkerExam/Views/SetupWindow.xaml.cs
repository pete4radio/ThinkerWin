using System.Windows;
using ThinkerExam.Models;

namespace ThinkerExam.Views;

public partial class SetupWindow : Window
{
    public SetupWindow()
    {
        InitializeComponent();
        var cfg = App.Config;
        ExamNameBox.Text = cfg.ExamName;
        AllowlistBox.Text = string.Join("\n", cfg.AllowedProcessNames);
    }

    private void SaveConfig_Click(object sender, RoutedEventArgs e) => ApplyAndSave();

    private void StartExam_Click(object sender, RoutedEventArgs e)
    {
        ApplyAndSave();
        var examWindow = new ExamWindow();
        examWindow.Show();
        Close();
    }

    private void ApplyAndSave()
    {
        var cfg = App.Config;
        cfg.ExamName = ExamNameBox.Text.Trim();
        cfg.AllowedProcessNames = AllowlistBox.Text
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var pwd = PasswordBox.Password;
        if (!string.IsNullOrWhiteSpace(pwd))
            cfg.SetPassword(pwd);

        cfg.Save();
        App.State.ExamName = cfg.ExamName;
        MessageBox.Show("Configuration saved.", "ThinkerExam", MessageBoxButton.OK,
            MessageBoxImage.Information);
    }
}
