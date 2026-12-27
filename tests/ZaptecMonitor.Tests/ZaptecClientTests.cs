using System.Net;
using System.Net.Http;
using Zaptec.Api;

namespace ZaptecMonitor.Tests;

public class ZaptecClientTests
{
    private static HttpResponseMessage Token() => FakeHttp.Json("""{ "access_token": "abc", "expires_in": 3600 }""");

    private static (ZaptecClient Client, FakeHttp Http) Create(Func<HttpRequestMessage, HttpResponseMessage> answer)
    {
        var http = new FakeHttp(r => r.RequestUri!.AbsolutePath == "/oauth/token" ? Token() : answer(r));
        return (new ZaptecClient("user", "password", new HttpClient(http)), http);
    }

    [Fact]
    public async Task The_state_is_read_from_the_observations()
    {
        var (client, _) = Create(_ => FakeHttp.Json("""
            [ { "stateId": 710, "valueAsString": "3" }, { "stateId": 513, "valueAsString": "7360.5" },
              { "stateId": 553, "valueAsString": "12.25" }, { "stateId": 718, "valueAsString": "0" }, { "stateId": 763, "valueAsString": "0" } ]
            """));
        var state = await client.GetStateAsync("id");
        Assert.Equal((ChargerOperationMode.ConnectedCharging, 7360.5, 12.25), (state.Mode, state.PowerWatts, state.SessionEnergyKwh));
        Assert.True(state is { CanStop: true, CanStart: false, NextScheduleEvent: null });
    }

    [Fact]
    public async Task The_login_is_reused()
    {
        var (client, http) = Create(_ => FakeHttp.Json("""{ "Data": [ { "Id": "1", "Name": "Home" } ] }"""));
        Assert.Equal("Home", Assert.Single(await client.GetChargersAsync()).Name);
        await client.GetChargersAsync();
        Assert.Single(http.Requests, r => r.Url.EndsWith("/oauth/token"));
    }

    [Fact]
    public async Task A_revoked_login_is_renewed_once()
    {
        int calls = 0;
        var (client, http) = Create(_ => ++calls == 1 ? new(HttpStatusCode.Unauthorized) : FakeHttp.Json("{}"));
        await client.StopChargingAsync("c1");
        Assert.Equal(2, http.Requests.Count(r => r.Url.EndsWith("/oauth/token")));
        Assert.EndsWith("/api/chargers/c1/sendCommand/506", http.Requests[^1].Url);

        (client, _) = Create(_ => new(HttpStatusCode.Unauthorized));
        await Assert.ThrowsAsync<ZaptecApiException>(() => client.GetChargersAsync());
    }

    [Fact]
    public async Task Starting_sends_the_resume_command()
    {
        var (client, http) = Create(_ => FakeHttp.Json("{}"));
        await client.StartChargingAsync("c1");
        Assert.Equal(HttpMethod.Post, http.Requests[^1].Method);
        Assert.EndsWith("/sendCommand/507", http.Requests[^1].Url);
    }

    [Fact]
    public async Task Zaptecs_own_explanation_is_shown()
    {
        var (client, _) = Create(_ => FakeHttp.Json("""{ "Code": 528, "Details": "Charging is not Paused" }""", HttpStatusCode.InternalServerError));
        var error = await Assert.ThrowsAsync<ZaptecApiException>(() => client.StartChargingAsync("c1"));
        Assert.Equal("Zaptec: Charging is not Paused", error.Message);
    }

    [Fact]
    public async Task A_wrong_password_is_explained()
    {
        var client = new ZaptecClient("u", "p", new HttpClient(new FakeHttp(_ => new(HttpStatusCode.BadRequest))));
        var error = await Assert.ThrowsAsync<ZaptecApiException>(() => client.GetChargersAsync());
        Assert.Contains("check username and password", error.Message);
    }

    [Fact]
    public async Task All_pages_of_sessions_are_read_and_voided_ones_left_out()
    {
        var (client, http) = Create(r => r.RequestUri!.Query.Contains("Cursor=next%2F1")
            ? FakeHttp.Json("""{ "Sessions": [ { "Id": "c", "StartDateTime": "2026-01-02T10:00:00", "Energy": 1 } ], "HasMore": false }""")
            : FakeHttp.Json("""
                { "HasMore": true, "Cursor": "next/1", "Sessions": [
                  { "Id": "a", "StartDateTime": "2026-01-01T10:00:00", "EndDateTime": "2026-01-01T12:00:00", "Energy": 5,
                    "EnergyDetails": [ { "Timestamp": "2026-01-01T12:00:00", "Energy": 3 }, { "Timestamp": "bad" }, { "Timestamp": "2026-01-01T11:00:00", "Energy": 2 } ] },
                  { "Id": "b", "StartDateTime": "2026-01-01T10:00:00", "Voided": true } ] }
                """));
        var sessions = await client.GetSessionsAsync("c1", DateTimeOffset.UnixEpoch, DateTimeOffset.UtcNow);

        Assert.Equal(["a", "c"], sessions.Select(s => s.Id));
        Assert.Equal(new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), sessions[0].Start);      // UTC, though it doesn't say so
        Assert.Equal([2, 3], sessions[0].Readings.Select(r => r.Kwh));
        Assert.Null(sessions[1].End);
    }
}
