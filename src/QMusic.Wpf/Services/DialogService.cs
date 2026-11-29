using System.Diagnostics;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using QMusic.Application.Localization;
using QMusic.Wpf.Views;

namespace QMusic.Wpf.Services;

public sealed class DialogService
{
    public bool Confirm(string title, string message)
    {
        var dialog = new ConfirmDialog(title, message)
        {
            Owner = System.Windows.Application.Current?.MainWindow
        };

        return dialog.ShowDialog() == true;
    }

    public string? PickFolder(string? initialDirectory)
    {
        var dialog = new OpenFolderDialog
        {
            Title = L.T("选择音乐下载目录"),
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public void OpenFolder(string path)
    {
        if (!Directory.Exists(path))
        {
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"\"{path}\"",
            UseShellExecute = true
        });
    }

    public void RevealFile(string filePath)
    {
        if (!File.Exists(filePath))
        {
            OpenFolder(Path.GetDirectoryName(filePath) ?? string.Empty);
            return;
        }

        Process.Start(new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = $"/select,\"{filePath}\"",
            UseShellExecute = true
        });
    }
}