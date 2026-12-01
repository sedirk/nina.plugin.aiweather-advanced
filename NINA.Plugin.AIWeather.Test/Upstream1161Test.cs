using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using AIWeather.Equipment;
using AIWeather.Models;
using AIWeather.Services;
using FluentAssertions;
using NUnit.Framework;
using Settings = global::AIWeather.Properties.Settings;

namespace NINA.Plugin.AIWeather.Test;

[TestFixture, NonParallelizable]
public class Upstream1161Test
{
    private readonly Dictionary<string, object> _previous = new();
    private string _root = null!;
    private AIWeatherSafetyMonitor _monitor = null!;
    private RecordingClock _clock = null!;
    private string? _previousWikiRoot;

    private void Set(string name, object value)
    {
        _previous.TryAdd(name, Settings.Default[name]);
        Settings.Default[name] = value;
    }

    [SetUp]
    public void SetUp()
    {
        _root = Directory.CreateTempSubdirectory("skysentinel-cycle-").FullName;
        _previousWikiRoot = LlmWikiRawWriter.RootOverride;
        LlmWikiRawWriter.RootOverride = Path.Combine(_root, "wiki");
        Set(nameof(Settings.FolderPath), Directory.CreateDirectory(Path.Combine(_root, "sky")).FullName);
        Set(nameof(Settings.CaptureMode), (int)CaptureMode.FolderWatch);
        Set(nameof(Settings.ClusterNodeMode), nameof(ClusterNodeMode.Standalone));
        Set(nameof(Settings.CheckIntervalMinutes), 5);
        Set(nameof(Settings.ClusterPollSeconds), 7);
        Set(nameof(Settings.AnalysisProvider), "Local");
        Set(nameof(Settings.UseSunAltitudeLimit), false);
        Set(nameof(Settings.UseAscomSafetyMonitor), false);
        Set(nameof(Settings.UseEnvironmentSafetyMonitor), false);
        Set(nameof(Settings.KeepDecisionFrames), false);
        Set(nameof(Settings.ConfirmTransitions), false);
        Set(nameof(Settings.WriteSafetyStatusFile), false);
        Set(nameof(Settings.DatasetEnabled), false);
        _clock = new RecordingClock();
        _monitor = new AIWeatherSafetyMonitor { MonitoringClock = _clock, CapturesFolder = Path.Combine(_root, "captures") };
    }

    [TearDown]
    public async Task TearDown()
    {
        _monitor.Disconnect();
        await _monitor.ShutdownAsync();
        foreach (var pair in _previous) Settings.Default[pair.Key] = pair.Value;
        _previous.Clear();
        LlmWikiRawWriter.RootOverride = _previousWikiRoot;
        Directory.Delete(_root, true);
    }

    [Test]
    public async Task RunningCheckTimerFollowsTheNewInterval()
    {
        (await _monitor.Connect(CancellationToken.None)).Should().BeTrue();
        _clock.Timer.Schedule.Should().Equal((TimeSpan.Zero, TimeSpan.FromMinutes(5)));
        Settings.Default.CheckIntervalMinutes = 2;
        Settings.Default.ClusterPollSeconds = 3;
        _clock.Timer.Schedule.Should().Equal((TimeSpan.Zero, TimeSpan.FromMinutes(5)),
            (TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(2)));
    }

    [Test]
    public async Task ReplicaHeartbeatRemainsIndependentOfTheLocalAnalysisInterval()
    {
        Set(nameof(Settings.ClusterNodeMode), nameof(ClusterNodeMode.Replica));
        Set(nameof(Settings.ClusterPrimaryUrl), "http://127.0.0.1:1");
        Set(nameof(Settings.ClusterSharedToken), "test-only-replica-heartbeat");
        Set(nameof(Settings.ClusterFailoverConfigSyncEnabled), false);
        Set(nameof(Settings.ClusterAutomaticFailoverEnabled), false);
        (await _monitor.Connect(CancellationToken.None)).Should().BeTrue();
        Settings.Default.CheckIntervalMinutes = 2;
        Settings.Default.ClusterPollSeconds = 3;
        _clock.Timer.Schedule.Should().Equal((TimeSpan.Zero, TimeSpan.FromSeconds(7)),
            (TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(3)));
    }

    [TestCase(true)]
    [TestCase(false)]
    public async Task VerdictPairsWithItsOwnCompletedCapture(bool writable)
    {
        using (var frame = new Bitmap(160, 120))
        {
            var random = new Random(7);
            for (int y = 0; y < frame.Height; y++)
                for (int x = 0; x < frame.Width; x++)
                {
                    var v = random.Next(8, 24);
                    frame.SetPixel(x, y, Color.FromArgb(v, v, v));
                }
            for (int i = 0; i < 60; i++) frame.SetPixel(random.Next(frame.Width), random.Next(frame.Height), Color.White);
            frame.Save(Path.Combine(Settings.Default.FolderPath, "allsky.png"), ImageFormat.Png);
        }
        if (!writable) File.WriteAllText(_monitor.CapturesFolder, "blocks the diagnostic capture directory");
        (await _monitor.Connect(CancellationToken.None)).Should().BeTrue();
        var announced = false;
        var readableAtHandoff = false;
        _monitor.PropertyChanged += (_, e) =>
        {
            if (_monitor.GetLatestResult() is not { } result) return;
            if (e.PropertyName == nameof(_monitor.IsSafe))
            {
                _monitor.GetCapturePath(result).Should().BeNull("diagnostic disk I/O follows the safety verdict");
                announced = true;
            }
            if (e.PropertyName == nameof(_monitor.LatestCapturePath))
            {
                announced.Should().BeTrue();
                var capture = _monitor.GetCapturePath(result)!;
                using var image = System.Drawing.Image.FromFile(capture);
                readableAtHandoff = image.Width == 160 && image.Height == 120;
            }
        };
        (await _monitor.ForceCheckAsync()).Should().NotBeNull();
        announced.Should().BeTrue();
        readableAtHandoff.Should().Be(writable);
    }

    // Observe the due time and repeat period passed to the actual scheduling API.
    // No real ticks, model requests, or wall-clock sleeps are needed to test rearming.
    private sealed class RecordingClock : TimeProvider
    {
        public RecordingTimer Timer { get; } = new();
        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Timer.Change(dueTime, period);
            return Timer;
        }
    }

    private sealed class RecordingTimer : ITimer
    {
        public List<(TimeSpan, TimeSpan)> Schedule { get; } = new();
        public bool Change(TimeSpan dueTime, TimeSpan period) { Schedule.Add((dueTime, period)); return true; }
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
