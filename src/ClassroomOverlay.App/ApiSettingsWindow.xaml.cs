using System.Windows;
using System.Windows.Media;
using ClassroomOverlay.App.Security;

namespace ClassroomOverlay.App;

public partial class ApiSettingsWindow : Window
{
    public ApiSettingsWindow()
    {
        InitializeComponent();
        UpdateConfigurationState();
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        var apiKey = ApiKeyInput.Password;
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            FeedbackText.Text = VolcengineCredentialStore.HasSavedApiKey()
                ? "当前已有配置；如需更换，请输入新的 API Key。"
                : "请输入 API Key。";
            return;
        }

        try
        {
            VolcengineCredentialStore.SaveApiKey(apiKey);
            ApiKeyInput.Clear();
            DialogResult = true;
        }
        catch (Exception ex)
        {
            FeedbackText.Text = $"保存失败：{ex.Message}";
        }
    }

    private void OnDeleteClick(object sender, RoutedEventArgs e)
    {
        if (!VolcengineCredentialStore.HasSavedApiKey())
        {
            FeedbackText.Text = "当前没有已保存的 API Key。";
            return;
        }

        var result = MessageBox.Show(
            this,
            "确定删除当前账户中保存的火山引擎 API Key？",
            "删除 API 配置",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        try
        {
            VolcengineCredentialStore.DeleteApiKey();
            ApiKeyInput.Clear();
            FeedbackText.Text = "已删除。下次开始转写前需要重新配置。";
            UpdateConfigurationState();
        }
        catch (Exception ex)
        {
            FeedbackText.Text = $"删除失败：{ex.Message}";
        }
    }

    private void UpdateConfigurationState()
    {
        var configured = VolcengineCredentialStore.HasSavedApiKey();
        ConfigStatusText.Text = configured ? "已配置（密钥不会回显）" : "尚未配置";
        ConfigStatusDot.Fill = new SolidColorBrush(configured
            ? Color.FromRgb(0x22, 0xC5, 0x5E)
            : Color.FromRgb(0xF9, 0x73, 0x16));
        DeleteButton.IsEnabled = configured;
    }
}
