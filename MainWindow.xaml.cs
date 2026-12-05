using Microsoft.Win32;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace DynamicIsland.Uninstaller;

public partial class MainWindow : Window
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "DynamicIsland";
    private static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DynamicIsland");

    public MainWindow()
    {
        InitializeComponent();
        PathBox.Text = FindInstallPath();
        StatusText.Text = File.Exists(PathBox.Text)
            ? "Приложение найдено. Проверь путь перед удалением."
            : "Автоматически найти DynamicIsland.exe не удалось. Нажми «Обзор…» и выбери файл приложения.";
    }

    private static string FindInstallPath()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            var value = key?.GetValue(ValueName)?.ToString();
            if (!string.IsNullOrWhiteSpace(value))
            {
                var path = value.Trim().Trim('"');
                if (File.Exists(path) && string.Equals(Path.GetFileName(path), "DynamicIsland.exe", StringComparison.OrdinalIgnoreCase))
                    return path;
            }
        }
        catch { }

        var beside = Path.Combine(AppContext.BaseDirectory, "DynamicIsland.exe");
        return File.Exists(beside) ? beside : beside;
    }

    private void Browse_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Выбери DynamicIsland.exe",
            Filter = "Dynamic Island (DynamicIsland.exe)|DynamicIsland.exe",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) == true) PathBox.Text = dialog.FileName;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private void Uninstall_Click(object sender, RoutedEventArgs e)
    {
        var target = Path.GetFullPath(PathBox.Text.Trim().Trim('"'));
        if (!File.Exists(target) || !string.Equals(Path.GetFileName(target), "DynamicIsland.exe", StringComparison.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Выбери существующий файл с точным именем DynamicIsland.exe.", "Файл не найден", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var dataText = RemoveDataBox.IsChecked == true
            ? "Также будут удалены настройки и логи приложения."
            : "Настройки и логи приложения останутся на компьютере.";
        var answer = MessageBox.Show(this,
            $"Удалить Dynamic Island?\n\nФайл: {target}\n\n{dataText}\n\nЭто действие нельзя отменить.",
            "Подтверждение удаления", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No);
        if (answer != MessageBoxResult.Yes) return;

        try
        {
            StopApp(target);
            RemoveStartupEntry();

            // Удаляем только основной exe, не трогая папку, соседние файлы или другие приложения.
            File.Delete(target);

            if (RemoveDataBox.IsChecked == true && Directory.Exists(DataDirectory))
                Directory.Delete(DataDirectory, recursive: true);

            MessageBox.Show(this, "Dynamic Island удалён. Можно закрыть это окно.", "Удаление завершено", MessageBoxButton.OK, MessageBoxImage.Information);
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                "Не удалось завершить удаление. Возможно, файл занят или у Windows нет разрешения.\n\n" + ex.Message,
                "Ошибка удаления", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private static void StopApp(string target)
    {
        var expected = Path.GetFullPath(target);
        foreach (var process in Process.GetProcessesByName("DynamicIsland"))
        {
            try
            {
                var actual = process.MainModule?.FileName;
                if (actual != null && string.Equals(Path.GetFullPath(actual), expected, StringComparison.OrdinalIgnoreCase))
                {
                    process.Kill(entireProcessTree: true);
                    if (!process.WaitForExit(5000)) throw new IOException("Dynamic Island не завершил работу за 5 секунд.");
                }
            }
            catch (System.ComponentModel.Win32Exception)
            {
                throw new IOException("Нет доступа к процессу Dynamic Island. Закрой приложение вручную и повтори удаление.");
            }
        }
    }

    private static void RemoveStartupEntry()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        key?.DeleteValue(ValueName, throwOnMissingValue: false);
    }
}
