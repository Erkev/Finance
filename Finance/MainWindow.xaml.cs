using System.Windows;
using System.Windows.Input;

namespace Finance;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        DataContext = new MainViewModel();
    }

    // Перетаскивание окна
    private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ButtonState == MouseButtonState.Pressed)
            DragMove();
    }

    // Кнопка свернуть
    private void Minimize_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    // Кнопка закрыть
    private void Close_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }
}