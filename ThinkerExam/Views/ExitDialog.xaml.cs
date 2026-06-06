using System.Windows;
using System.Windows.Input;

namespace ThinkerExam.Views;

public partial class ExitDialog : Window
{
    public ExitDialog()
    {
        InitializeComponent();
    }

    private void Confirm_Click(object sender, RoutedEventArgs e) => TryExit();

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void PasswordBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) TryExit();
    }

    private void TryExit()
    {
        if (App.Config.VerifyPassword(PasswordBox.Password))
        {
            DialogResult = true;
            Close();
        }
        else
        {
            ErrorLabel.Text = "Incorrect password.";
            PasswordBox.Clear();
            PasswordBox.Focus();
        }
    }
}
