namespace ZaptecMonitor.Tests;

public sealed class AppSettingsTests : IDisposable
{
    private readonly TempFolder _temp = new();
    private string FilePath => _temp.File(@"ZaptecMonitor\settings.json");
    public void Dispose() => _temp.Dispose();

    // A price section keeps Load from looking at the settings of other apps on this PC
    private static AppSettings Settings() => new()
    {
        Zaptec = { Username = "me", Password = "s3cret-æøå", PollIntervalMinutes = 5 },
        Schedule = { Enabled = true, From = "22:00" },
        Price = new() { SupplierId = "grid" },
    };

    [Fact]
    public void Saved_settings_come_back_and_the_password_is_never_in_plain_text()
    {
        var settings = Settings();
        settings.Save(FilePath);
        Assert.Equal("s3cret-æøå", settings.Zaptec.Password);      // still usable after saving
        Assert.DoesNotContain("s3cret", File.ReadAllText(FilePath));

        var loaded = AppSettings.Load(FilePath);
        Assert.Equal("s3cret-æøå", loaded.Zaptec.Password);
        Assert.Equal(("me", 5, "22:00", "grid"), (loaded.Zaptec.Username, loaded.Zaptec.PollIntervalMinutes, loaded.Schedule.From, loaded.Price!.SupplierId));
        Assert.Equal(FilePath, loaded.LoadedFrom);
    }

    [Fact]
    public void A_password_from_another_pc_is_dropped()
    {
        var other = Convert.ToBase64String(new byte[64]);
        File.WriteAllText(_temp.File("s.json"), $$"""{ "Zaptec": { "Username": "me", "ProtectedPassword": "{{other}}" }, "Price": {} }""");
        var loaded = AppSettings.Load(_temp.File("s.json"));
        Assert.Equal("", loaded.Zaptec.Password);
        Assert.False(loaded.Zaptec.HasCredentials);
    }

    [Fact]
    public void A_file_edited_by_hand_may_have_comments_and_too_short_intervals()
    {
        File.WriteAllText(_temp.File("s.json"), """{ /* mine */ "zaptec": { "pollIntervalMinutes": 0, }, "schedule": null, "price": {} }""");
        var loaded = AppSettings.Load(_temp.File("s.json"));
        Assert.Equal(AppSettings.MinPollMinutes, loaded.Zaptec.PollIntervalMinutes);
        Assert.NotNull(loaded.Schedule);
    }

    [Fact]
    public void A_clone_can_be_changed_on_its_own()
    {
        var settings = Settings();
        var clone = settings.Clone();
        clone.Schedule.From = "01:00";
        clone.Price!.SupplierId = "other";
        Assert.Equal(("22:00", "grid"), (settings.Schedule.From, settings.Price!.SupplierId));
        Assert.Equal("s3cret-æøå", clone.Zaptec.Password);
    }
}
