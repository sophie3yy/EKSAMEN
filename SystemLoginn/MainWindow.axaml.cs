using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace SystemLoginn;

public partial class MainWindow : Window
{
    private AccountService _accountService = null!;
    private AppDbContext _db = null!;

    public MainWindow()
    {
        InitializeComponent();

        _db = new AppDbContext();
        _accountService = new AccountService(_db, new PasswordHasher());

        // Skjul tabs ved start
        var tabControl = this.FindControl<TabControl>("TabControl");
        foreach (var item in tabControl.Items)
        {
            if (item is TabItem tab) tab.IsVisible = false;
        }

        var loginTab = this.FindControl<TabItem>("LoginTab");
        loginTab.IsVisible = true;
        loginTab.IsSelected = true;

        this.FindControl<Button>("LogoutButton").IsVisible = false;

        _ = EnsureDbAndSeedAsync();
    }

    // Hvis Rider/Avalonia ikke autogenererer InitializeComponent korrekt,
    // så er det her den sikre løsning:
    private void InitializeComponent()
    {
        AvaloniaXamlLoader.Load(this);
    }

    private async Task EnsureDbAndSeedAsync()
    {
        if (await _db.Database.EnsureCreatedAsync())
        {
            await _accountService.NewAccountAsync("Group6@dtu.dk", "Gruppe6", true, "Group6@dtu.dk");
            this.FindControl<TextBox>("LogOutput").Text += "DB created + Group6 user added\n";
        }
    }

    private async void LoginButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var username = this.FindControl<TextBox>("LoginUsername").Text ?? "";
        var password = this.FindControl<TextBox>("LoginPassword").Text ?? "";
        var log = this.FindControl<TextBox>("LogOutput");

        var (success, message, needsReset, token) = await _accountService.TryLoginAsync(username, password);
        log.Text += message + "\n";

        if (!success && needsReset && token != null)
            log.Text += $"[DEMO MAIL] Reset-token: {token}\n";

        if (!success) return;

        // Vis robot tab
        var loginTab = this.FindControl<TabItem>("LoginTab");
        var robotTab = this.FindControl<TabItem>("RobotTab");

        loginTab.IsVisible = false;
        robotTab.IsVisible = true;
        robotTab.IsSelected = true;

        this.FindControl<Button>("LogoutButton").IsVisible = true;

        log.Text += "Login succesfuld \n";
    }

    private void LogoutButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var log = this.FindControl<TextBox>("LogOutput");
        var loginTab = this.FindControl<TabItem>("LoginTab");
        var robotTab = this.FindControl<TabItem>("RobotTab");

        robotTab.IsVisible = false;
        loginTab.IsVisible = true;
        loginTab.IsSelected = true;

        this.FindControl<Button>("LogoutButton").IsVisible = false;
        log.Text += "Logged out\n";
    }

    private void ClearLogButton_OnClick(object? sender, RoutedEventArgs e)
    {
        this.FindControl<TextBox>("LogOutput").Text = "";
    }

    private async void RecreateDatabaseButton_OnClick(object? sender, RoutedEventArgs e)
    {
        await _db.Database.EnsureDeletedAsync();

        _db.Dispose();
        _db = new AppDbContext();
        _accountService = new AccountService(_db, new PasswordHasher());

        await EnsureDbAndSeedAsync();
        this.FindControl<TextBox>("LogOutput").Text += "Database recreated\n";
    }

    private async void RunRobotButton_OnClick(object? sender, RoutedEventArgs e)
    {
        var log = this.FindControl<TextBox>("LogOutput");

        try
        {
            log.Text += "Sender robot-kode...\n";

            var ip = "172.20.254.203"; // <- SÆT JERES ROBOT IP HER
            var script = RobotService.BuildMotionOnlyScript();

            await RobotService.SendUrScriptAsync(ip, script);

            log.Text += "Robot kode sendt (robotten burde køre NU)\n";
        }
        catch (Exception ex)
        {
            log.Text += $"Robot-fejl: {ex.Message}\n";
        }
    }
}



