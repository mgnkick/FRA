using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Win32;

namespace FreedomRemoteAssistant;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(args));
    }
}

internal sealed class MainForm : Form
{
    private readonly string settingsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Freedom", "FRA", "settings.json");
    private readonly HttpClient hostHttp = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly HttpClient clientHttp = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly TextBox server = new() { Text = "http://192.168.110.118:8091", Width = 360 };
    private readonly TextBox hostToken = new() { UseSystemPasswordChar = true, Width = 360 };
    private readonly TextBox operatorToken = new() { UseSystemPasswordChar = true, Width = 360 };
    private readonly TextBox deviceId = new() { Text = Environment.MachineName, Width = 260 };
    private readonly TextBox displayName = new() { Text = Environment.MachineName, Width = 260 };
    private readonly TextBox operatorName = new() { Text = Environment.UserName, Width = 260 };
    private readonly TextBox organization = new() { Text = "Фридом", Width = 260 };
    private readonly ComboBox theme = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260 };
    private readonly CheckBox enableHost = new() { Text = "Host — принимать запросы на этот компьютер", AutoSize = true };
    private readonly CheckBox enableClient = new() { Text = "Client — подключаться к другим компьютерам", AutoSize = true };
    private readonly TabControl tabs = new() { Dock = DockStyle.Fill };
    private readonly Label hostStatus = new() { AutoSize = true, Text = "Host не запущен" };
    private readonly Label clientStatus = new() { AutoSize = true, Text = "Готов к работе" };
    private readonly Label incoming = new() { AutoSize = true, MaximumSize = new Size(600, 0) };
    private readonly Button hostStart = new() { Text = "Запустить Host", AutoSize = true };
    private readonly Button allow = new() { Text = "Разрешить", Enabled = false, AutoSize = true };
    private readonly Button deny = new() { Text = "Отклонить", Enabled = false, AutoSize = true };
    private readonly Button refresh = new() { Text = "Обновить список", AutoSize = true };
    private readonly Button request = new() { Text = "Запросить подключение", Enabled = false, AutoSize = true };
    private readonly ListView devices = new() { View = View.Details, FullRowSelect = true, GridLines = true, Dock = DockStyle.Top, Height = 250 };
    private readonly System.Windows.Forms.Timer hostTimer = new() { Interval = 15000 };
    private Guid? pendingRequest;
    private bool hostRunning;
    private bool busy;
    private readonly string launchMode;

    public MainForm(string[] args)
    {
        launchMode = args.Contains("--admin", StringComparer.OrdinalIgnoreCase) ? "admin" :
            args.Contains("--host", StringComparer.OrdinalIgnoreCase) ? "host" : "both";
    {
        Text = "Freedom Remote Assistant";
        MinimumSize = new Size(760, 650);
        Size = new Size(900, 760);
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Color.FromArgb(22, 27, 31);
        ForeColor = Color.FromArgb(235, 242, 238);
        Font = new Font("Segoe UI", 10F);

        var header = new Label { Text = "FREEDOM  /  REMOTE ASSISTANT", AutoSize = true, Font = new Font("Segoe UI Semibold", 20F), ForeColor = Color.FromArgb(80, 210, 135) };
        var intro = new Label { Text = "Одно приложение. Выберите роли, которые нужны этому компьютеру. Можно включить обе.", AutoSize = true };
        var roles = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(12), BackColor = Color.FromArgb(35, 44, 48) };
        roles.Visible = false; // Role selection is performed by the installer.
        roles.Controls.Add(enableHost);
        roles.Controls.Add(enableClient);
        var apply = new Button { Text = "Сохранить выбор ролей", AutoSize = true };
        apply.Click += (_, _) => SaveSettings();
        roles.Controls.Add(apply);

        var settings = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, Padding = new Padding(0, 10, 0, 10) };
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
        settings.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        AddRow(settings, "Адрес FRA Server", server);
        AddRow(settings, "Токен Host", hostToken);
        AddRow(settings, "Токен Client", operatorToken);
        AddRow(settings, "ID устройства", deviceId);
        AddRow(settings, "Имя компьютера", displayName);
        AddRow(settings, "Имя специалиста", operatorName);
        AddRow(settings, "Организация", organization);
        theme.Items.AddRange(new object[] { "Системная", "Светлая", "Тёмная" });
        theme.SelectedIndex = 0;
        AddRow(settings, "Цветовая схема", theme);
        theme.SelectedIndexChanged += (_, _) => ApplyTheme();

        var configTab = new TabPage("Настройки") { BackColor = Color.FromArgb(22, 27, 31), ForeColor = ForeColor, AutoScroll = true };
        var configStack = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(18) };
        configStack.Controls.Add(new Label { Text = "ПОДКЛЮЧЕНИЕ К СЕРВЕРУ", AutoSize = true, ForeColor = Color.FromArgb(80, 210, 135) });
        configStack.Controls.Add(settings);
        configTab.Controls.Add(configStack);

        var hostTab = new TabPage("Host") { BackColor = Color.FromArgb(22, 27, 31), ForeColor = ForeColor };
        var hostStack = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(22) };
        hostStack.Controls.Add(new Label { Text = "Этот компьютер доступен специалистам вашей организации только после вашего согласия.", AutoSize = true, MaximumSize = new Size(650, 0) });
        hostStack.Controls.Add(hostStart);
        hostStack.Controls.Add(hostStatus);
        hostStack.Controls.Add(new Label { Text = "ВХОДЯЩИЙ ЗАПРОС", AutoSize = true, ForeColor = Color.FromArgb(80, 210, 135), Font = new Font("Segoe UI Semibold", 12F) });
        hostStack.Controls.Add(incoming);
        var consentButtons = new FlowLayoutPanel { AutoSize = true };
        consentButtons.Controls.Add(allow);
        consentButtons.Controls.Add(deny);
        hostStack.Controls.Add(consentButtons);
        hostTab.Controls.Add(hostStack);

        var clientTab = new TabPage("Client") { BackColor = Color.FromArgb(22, 27, 31), ForeColor = ForeColor };
        var clientStack = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(22) };
        clientStack.Controls.Add(new Label { Text = "Выберите компьютер в каталоге и отправьте запрос на поддержку.", AutoSize = true });
        devices.Columns.Add("Компьютер", 250);
        devices.Columns.Add("ID устройства", 210);
        devices.Columns.Add("Статус", 100);
        clientStack.Controls.Add(refresh);
        clientStack.Controls.Add(devices);
        clientStack.Controls.Add(request);
        clientStack.Controls.Add(clientStatus);
        clientTab.Controls.Add(clientStack);

        configTab.Name = "Settings";
        hostTab.Name = "Host";
        clientTab.Name = "Admin";
        tabs.TabPages.Add(configTab);
        if (launchMode is "host" or "both") tabs.TabPages.Add(hostTab);
        if (launchMode is "admin" or "both") tabs.TabPages.Add(clientTab);
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Padding = new Padding(22) };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var heading = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        heading.Controls.Add(header);
        heading.Controls.Add(intro);
        root.Controls.Add(heading, 0, 0);
        root.Controls.Add(tabs, 0, 1);
        Controls.Add(root);

        hostStart.Click += async (_, _) => await StartHostAsync();
        allow.Click += async (_, _) => await DecideAsync(true);
        deny.Click += async (_, _) => await DecideAsync(false);
        refresh.Click += async (_, _) => await RefreshDevicesAsync();
        request.Click += async (_, _) => await RequestConnectionAsync();
        devices.SelectedIndexChanged += (_, _) => request.Enabled = devices.SelectedItems.Count == 1 && enableClient.Checked;
        hostTimer.Tick += async (_, _) => await PollHostAsync();

        LoadSettings();
        ApplyTheme();
        FormClosed += (_, _) => { hostTimer.Stop(); hostHttp.Dispose(); clientHttp.Dispose(); };
    }

    private static void AddRow(TableLayoutPanel panel, string caption, Control input)
    {
        int row = panel.RowCount++;
        panel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        panel.Controls.Add(new Label { Text = caption, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 6, 8, 6) }, 0, row);
        input.Margin = new Padding(0, 3, 0, 8);
        input.Anchor = AnchorStyles.Left;
        panel.Controls.Add(input, 1, row);
    }

    private void LoadSettings()
    {
        try
        {
            if (!File.Exists(settingsPath)) { enableHost.Checked = true; enableClient.Checked = true; return; }
            var s = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath));
            if (s is null) return;
            enableHost.Checked = s.HostEnabled;
            enableClient.Checked = s.ClientEnabled;
            server.Text = s.ServerUrl;
            deviceId.Text = string.IsNullOrWhiteSpace(s.DeviceId) ? Environment.MachineName : s.DeviceId;
            displayName.Text = string.IsNullOrWhiteSpace(s.DisplayName) ? Environment.MachineName : s.DisplayName;
            operatorName.Text = string.IsNullOrWhiteSpace(s.OperatorName) ? Environment.UserName : s.OperatorName;
            organization.Text = s.Organization;
            theme.SelectedIndex = s.Theme switch { "Light" => 1, "Dark" => 2, _ => 0 };
        }
        catch { enableHost.Checked = enableClient.Checked = true; }
        if (theme.SelectedIndex < 0) theme.SelectedIndex = 0;
        ApplyTheme();
        ApplyRoles();
    }

    private void SaveSettings()
    {
        if (!enableHost.Checked && !enableClient.Checked)
        {
            MessageBox.Show("Выберите хотя бы одну роль.", "FRA", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        File.WriteAllText(settingsPath, JsonSerializer.Serialize(new AppSettings(enableHost.Checked, enableClient.Checked,
            server.Text.Trim(), deviceId.Text.Trim(), displayName.Text.Trim(), operatorName.Text.Trim(), organization.Text.Trim(),
            theme.SelectedIndex switch { 1 => "Light", 2 => "Dark", _ => "System" })));
        ApplyRoles();
        MessageBox.Show("Выбор ролей сохранён.", "Freedom Remote Assistant", MessageBoxButtons.OK, MessageBoxIcon.Information);
    }

    private void ApplyTheme()
    {
        bool systemDark = Registry.GetValue(@"HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize", "AppsUseLightTheme", 1) is int light && light == 0;
        bool dark = theme.SelectedIndex == 2 || (theme.SelectedIndex == 0 && systemDark);
        Color background = dark ? Color.FromArgb(22, 27, 31) : Color.FromArgb(248, 250, 249);
        Color surface = dark ? Color.FromArgb(35, 44, 48) : Color.FromArgb(232, 239, 235);
        Color foreground = dark ? Color.FromArgb(235, 242, 238) : Color.FromArgb(30, 40, 35);
        BackColor = background;
        ForeColor = foreground;
        ApplyThemeToControls(this, background, surface, foreground, dark);
        Invalidate(true);
    }

    private static void ApplyThemeToControls(Control parent, Color background, Color surface, Color foreground, bool dark)
    {
        foreach (Control control in parent.Controls)
        {
            control.ForeColor = foreground;
            if (control is TabPage || control is Form || control is Panel || control is TableLayoutPanel ||
                control is FlowLayoutPanel || control is GroupBox)
                control.BackColor = control is TabPage ? background : surface;
            else if (control is TextBoxBase || control is ComboBox || control is ListView)
            {
                control.BackColor = dark ? Color.FromArgb(18, 22, 25) : Color.White;
                control.ForeColor = foreground;
            }
            else if (control is Button button)
            {
                button.BackColor = dark ? Color.FromArgb(48, 61, 58) : Color.FromArgb(220, 235, 226);
                button.ForeColor = foreground;
                button.FlatStyle = FlatStyle.Flat;
            }
            ApplyThemeToControls(control, background, surface, foreground, dark);
        }
    }

    private void ApplyRoles()
    {
        enableHost.Checked = launchMode is "host" or "both";
        enableClient.Checked = launchMode is "admin" or "both";
        hostStart.Enabled = enableHost.Checked && !hostRunning;
        refresh.Enabled = enableClient.Checked;
        request.Enabled = enableClient.Checked && devices.SelectedItems.Count == 1;
    }

    private bool ValidateCommon(bool host)
    {
        string selectedToken = host ? hostToken.Text : operatorToken.Text;
        if (!Uri.TryCreate(server.Text.TrimEnd('/') + "/", UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(selectedToken))
        {
            MessageBox.Show("Укажите корректный адрес сервера и токен выбранной роли.", "FRA", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }
        return true;
    }

    private string Url(string path) => server.Text.TrimEnd('/') + "/" + path;
    private void Auth(bool host)
    {
        var target = host ? hostHttp : clientHttp;
        target.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", (host ? hostToken.Text : operatorToken.Text).Trim());
    }

    private async Task StartHostAsync()
    {
        if (busy || !ValidateCommon(true)) return;
        if (string.IsNullOrWhiteSpace(deviceId.Text) || string.IsNullOrWhiteSpace(displayName.Text)) return;
        busy = true;
        try
        {
            Auth(true);
            using var response = await hostHttp.PostAsJsonAsync(Url("api/hosts/register"),
                new { deviceId = deviceId.Text.Trim(), displayName = displayName.Text.Trim() });
            response.EnsureSuccessStatusCode();
            hostRunning = true;
            hostStatus.Text = "Компьютер зарегистрирован. Поддерживаем связь с сервером…";
            hostStart.Enabled = false;
            server.Enabled = hostToken.Enabled = deviceId.Enabled = displayName.Enabled = false;
            await PollHostAsync();
            hostTimer.Start();
        }
        catch (Exception ex) { hostStatus.Text = "Ошибка: " + ex.Message; }
        finally { busy = false; }
    }

    private async Task PollHostAsync()
    {
        if (busy || !hostRunning || pendingRequest.HasValue) return;
        busy = true;
        try
        {
            Auth(true);
            using var hb = await hostHttp.PostAsJsonAsync(Url("api/hosts/heartbeat"), new { deviceId = deviceId.Text.Trim() });
            hb.EnsureSuccessStatusCode();
            using var response = await hostHttp.GetAsync(Url($"api/hosts/{Uri.EscapeDataString(deviceId.Text.Trim())}/requests/next"));
            if (response.StatusCode == HttpStatusCode.NoContent) return;
            response.EnsureSuccessStatusCode();
            var item = await response.Content.ReadFromJsonAsync<SupportRequest>();
            if (item is null) return;
            pendingRequest = item.RequestId;
            incoming.Text = $"Специалист: {item.OperatorName}\nОрганизация: {item.Organization}\nВремя: {item.CreatedUtc.LocalDateTime:g}\n\nРазрешить запрос на поддержку?";
            allow.Enabled = deny.Enabled = true;
            hostStatus.Text = "Ожидается ваше решение";
            System.Media.SystemSounds.Exclamation.Play();
        }
        catch (Exception ex) { hostStatus.Text = "Связь с сервером: " + ex.Message; }
        finally { busy = false; }
    }

    private async Task DecideAsync(bool approved)
    {
        if (busy || !pendingRequest.HasValue) return;
        busy = true;
        try
        {
            Auth(true);
            using var response = await hostHttp.PostAsJsonAsync(Url($"api/requests/{pendingRequest.Value:D}/decision"), new { approved });
            response.EnsureSuccessStatusCode();
            incoming.Text = approved ? "Запрос разрешён. Передача экрана ещё не реализована в этой версии." : "Запрос отклонён.";
            hostStatus.Text = approved ? "Согласие зарегистрировано" : "Запрос отклонён";
            pendingRequest = null;
            allow.Enabled = deny.Enabled = false;
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "FRA Host", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        finally { busy = false; }
    }

    private async Task RefreshDevicesAsync()
    {
        if (busy || !ValidateCommon(false)) return;
        busy = true;
        refresh.Enabled = request.Enabled = false;
        try
        {
            Auth(false);
            using var response = await clientHttp.GetAsync(Url("api/devices"));
            response.EnsureSuccessStatusCode();
            var items = await response.Content.ReadFromJsonAsync<List<DeviceInfo>>() ?? new();
            devices.Items.Clear();
            foreach (var item in items)
            {
                var row = new ListViewItem(item.DisplayName);
                row.SubItems.Add(item.DeviceId);
                row.SubItems.Add(item.Online ? "В сети" : "Не в сети");
                row.Tag = item;
                devices.Items.Add(row);
            }
            clientStatus.Text = $"Компьютеров: {items.Count}; в сети: {items.Count(x => x.Online)}.";
        }
        catch (Exception ex) { clientStatus.Text = "Ошибка: " + ex.Message; }
        finally { busy = false; refresh.Enabled = true; request.Enabled = devices.SelectedItems.Count == 1; }
    }

    private async Task RequestConnectionAsync()
    {
        if (busy || devices.SelectedItems.Count != 1 || !ValidateCommon(false)) return;
        if (devices.SelectedItems[0].Tag is not DeviceInfo device) return;
        if (!device.Online) { MessageBox.Show("Компьютер не в сети.", "FRA", MessageBoxButtons.OK, MessageBoxIcon.Information); return; }
        busy = true;
        refresh.Enabled = request.Enabled = false;
        try
        {
            Auth(false);
            using var response = await clientHttp.PostAsJsonAsync(Url("api/requests"), new
            {
                deviceId = device.DeviceId,
                operatorName = operatorName.Text.Trim(),
                organization = organization.Text.Trim()
            });
            response.EnsureSuccessStatusCode();
            var result = await response.Content.ReadFromJsonAsync<CreatedRequest>();
            clientStatus.Text = result is null ? "Запрос отправлен." : $"Запрос отправлен. ID: {result.RequestId:D}. Ожидается согласие.";
        }
        catch (Exception ex) { clientStatus.Text = "Ошибка отправки: " + ex.Message; }
        finally { busy = false; refresh.Enabled = true; request.Enabled = devices.SelectedItems.Count == 1; }
    }

    private sealed record AppSettings(bool HostEnabled, bool ClientEnabled, string ServerUrl,
        string DeviceId, string DisplayName, string OperatorName, string Organization, string Theme = "System");
    private sealed record DeviceInfo(string DeviceId, string DisplayName, DateTimeOffset LastSeenUtc, bool Online);
    private sealed record SupportRequest(Guid RequestId, string DeviceId, string OperatorName,
        string Organization, DateTimeOffset CreatedUtc, DateTimeOffset ExpiresUtc);
    private sealed record CreatedRequest(Guid RequestId, string DeviceId, string OperatorName,
        string Organization, DateTimeOffset CreatedUtc, DateTimeOffset ExpiresUtc);
}
