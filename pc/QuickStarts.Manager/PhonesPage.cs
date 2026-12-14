using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using QRCoder;
using QuickStarts.Core;

namespace QuickStarts.Manager;

/// <summary>Pairing and the paired phones.</summary>
public partial class MainWindow
{
    private DateTimeOffset _codeExpires;
    private string _codeText = "";
    private string _shownDevices = "?";

    private void ShowDevices(List<DeviceInfo> devices)
    {
        var key = string.Join('|', devices.Select(d => $"{d.Id}{d.LastSeen > DateTimeOffset.UtcNow.AddMinutes(-2)}"));
        if (key == _shownDevices) return;   // rebuilding would drop keyboard focus
        if (_codeText.Length > 0 && devices.Any(d => d.PairedAt > _codeExpires - PairingSecrets.Lifetime))
            HideCode("Phone paired.");
        _shownDevices = key;
        Empty.Visibility = devices.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        Devices.Children.Clear();
        foreach (var device in devices) Devices.Children.Add(DeviceRow(device));
    }

    private UIElement DeviceRow(DeviceInfo device)
    {
        var row = new DockPanel { Margin = new Thickness(0, 10, 0, 0) };
        var remove = new Button { Content = "Remove", Style = (Style)FindResource("DangerButton") };
        AutomationProperties.SetName(remove, $"Remove {device.Name}");
        remove.Click += async (_, _) =>
        {
            if (!MessageDialog.Show(this, $"Remove {device.Name}?", "It will need pairing again before it can control this PC.", confirm: true, okText: "Remove")) return;
            await AskAsync(new IpcRequest("remove", device.Id));
            await RefreshStatusAsync();
        };
        DockPanel.SetDock(remove, Dock.Right);
        row.Children.Add(remove);

        var glyph = new TextBlock { Text = "", FontFamily = new("Segoe Fluent Icons, Segoe MDL2 Assets"), FontSize = 24, Margin = new Thickness(0, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(glyph, Dock.Left);
        row.Children.Add(glyph);

        var online = device.LastSeen > DateTimeOffset.UtcNow.AddMinutes(-2);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = device.Name, FontWeight = FontWeights.SemiBold });
        var sub = new TextBlock { Text = online ? "● Connected now" : $"Paired {device.PairedAt.LocalDateTime:d MMM yyyy}" };
        sub.SetResourceReference(TextBlock.ForegroundProperty, online ? "Ok" : "Muted");
        text.Children.Add(sub);
        row.Children.Add(text);
        return row;
    }

    private async void OnPair(object sender, RoutedEventArgs e)
    {
        var reply = await AskAsync(new IpcRequest("startPairing"));
        if (reply?.Code is not { } code) { HideCode("Quick Starts did not answer."); return; }
        _codeText = JsonSerializer.Serialize(code, Json.Default.PairingCode);
        _codeExpires = DateTimeOffset.UtcNow + PairingSecrets.Lifetime;

        using var data = QRCodeGenerator.GenerateQrCode(_codeText, QRCodeGenerator.ECCLevel.M);
        var image = new BitmapImage();
        image.BeginInit();
        image.StreamSource = new MemoryStream(new PngByteQRCode(data).GetGraphic(8));
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.EndInit();
        Code.Source = image;
        CodeBox.Visibility = Copy.Visibility = Visibility.Visible;
        Pair.Content = "Show a new code";
        TickCode();
    }

    private void TickCode()
    {
        if (_codeText.Length == 0) return;
        var left = _codeExpires - DateTimeOffset.UtcNow;
        if (left <= TimeSpan.Zero) HideCode("That code expired. Show a new one.");
        else Hint.Text = $"Scan with the Quick Starts phone app. It works once and expires in {left:m\\:ss}.";
    }

    private void HideCode(string message)
    {
        if (CodeBox == null) return;
        CodeBox.Visibility = Copy.Visibility = Visibility.Collapsed;
        Code.Source = null;
        _codeText = "";
        Hint.Text = message;
        Pair.Content = "Show pairing code";
    }

    private void OnCopy(object sender, RoutedEventArgs e)
    {
        try
        {
            Clipboard.SetText(_codeText);
            MessageDialog.Show(this, "Code copied", "Anyone with this text can pair until the code expires.");
        }
        catch (COMException) { MessageDialog.Show(this, "Not copied", "The clipboard is busy. Try again."); }
    }
}
