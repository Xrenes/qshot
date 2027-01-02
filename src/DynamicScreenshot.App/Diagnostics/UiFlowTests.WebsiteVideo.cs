using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using DynamicScreenshot.App.Capture;
using DynamicScreenshot.App.Interop;
using DynamicScreenshot.Core.Settings;
using DynamicScreenshot.Core.Imaging;

namespace DynamicScreenshot.App.Diagnostics;

/// <summary>
/// A short video of QShot at work on QRARG's public Projects page, for the landing page: the same real input as the
/// pictures, slower, while only Edge's page area is recorded (nothing else on the screen). Each chapter lasts at least
/// as long as its spoken line in the script (<c>DS_VIDEO_SCRIPT</c>: one "seconds|text" line per chapter); the
/// chapters' start times go to chapters.txt so the voice and captions can be laid over the recording afterwards.
/// Run with <c>--selftest --video --report &lt;folder&gt;</c>, with <c>DS_FFMPEG</c> naming ffmpeg.exe.
/// </summary>
internal static partial class UiFlowTests
{
    public static Task<(bool Passed, string Details)> WebsiteVideoAsync(string folder) =>
        BrowserFixture.RunOnWebPageAsync(folder, PicturesPage, "QRARG", async (page, _) =>
        {
            string? ffmpeg = Environment.GetEnvironmentVariable("DS_FFMPEG");
            string? scriptFile = Environment.GetEnvironmentVariable("DS_VIDEO_SCRIPT");
            if (ffmpeg is null || !File.Exists(ffmpeg) || scriptFile is null || !File.Exists(scriptFile))
            {
                return (false, "DS_FFMPEG and DS_VIDEO_SCRIPT must name ffmpeg.exe and the script.");
            }

            var lengths = File.ReadAllLines(scriptFile).Where(l => l.Contains('|'))
                .Select(l => double.Parse(l.Split('|')[0], System.Globalization.CultureInfo.InvariantCulture)).ToList();
            var check = new Checklist();
            double scale = Monitors.FromPoint(Monitors.GetAll(), page.X + (page.Width / 2), page.Y + (page.Height / 2)).Scale;
            double middle = page.Width / scale / 2;
            double bottom = page.Height / scale;
            Point At(double fromMiddle, double y) => new(page.X + ((middle + fromMiddle) * scale), page.Y + (y * scale));

            // The mouse rests on the page first: over the taskbar, Windows would show previews of other windows.
            InputDriver.MoveTo(At(700, 700));
            await Task.Delay(1500); // the page settles, and any taskbar preview closes
            using var recorder = new PageRecorder(ffmpeg, page, Path.Combine(folder, "raw.mp4"));
            var starts = new List<double>();
            var clock = Stopwatch.StartNew();
            // A chapter lasts at least as long as its line, plus a breath.
            async Task Hold()
            {
                if (starts.Count > 0)
                {
                    double end = starts[^1] + lengths[starts.Count - 1] + 0.35;
                    while (clock.Elapsed.TotalSeconds < end)
                    {
                        await Task.Delay(30);
                    }
                }
            }

            async Task Chapter()
            {
                await Hold();
                starts.Add(clock.Elapsed.TotalSeconds);
            }

            await Chapter(); // 1: the page, QShot introduced
            await Task.Delay(1200);
            var coordinator = new CaptureCoordinator();
            try
            {
                await Chapter(); // 2: select
                coordinator.Start(new AppSettings());
                await Task.Delay(900);
                var overlay = Overlays().FirstOrDefault(o => o.Monitor.IsPrimary);
                check.Expect(overlay is not null, "the overlay opens over the page");
                if (overlay is null)
                {
                    return check.Result("no overlay");
                }

                await InputDriver.DragAsync(At(-565, 112), At(565, 532), steps: 60);
                await RestMouseAsync(At(700, 700));

                await Chapter(); // 3: the magnifier
                await InputDriver.PressAsync(At(565, 532));
                await InputDriver.GlideAsync(At(565, 532), At(590, 552), steps: 30);
                await Task.Delay(1500);
                await InputDriver.GlideAsync(At(590, 552), At(565, 532), steps: 30);
                await InputDriver.ReleaseAsync();
                await RestMouseAsync(At(700, 700));

                await Chapter(); // 4: marks
                await InputDriver.KeysAsync((byte)'R');
                await InputDriver.DragAsync(At(-262, 314), At(248, 358), steps: 24);
                await InputDriver.KeysAsync((byte)'A');
                await InputDriver.DragAsync(At(440, 232), At(266, 326), steps: 20);
                await InputDriver.KeysAsync((byte)'N');
                await InputDriver.ClickAsync(At(-215, 155));
                await InputDriver.ClickAsync(At(-292, 336));
                await InputDriver.ClickAsync(At(-190, 483));
                await InputDriver.KeysAsync((byte)'T');
                await InputDriver.ClickAsync(At(342, 196));
                await InputDriver.KeysAsync(InputDriver.Shift, (byte)'O');
                await InputDriver.TypeAsync("ur work");
                await InputDriver.KeysAsync(InputDriver.Enter);

                await Chapter(); // 5: marker and colors
                await InputDriver.KeysAsync((byte)'H');
                await PickSwatchAsync(overlay, c => c.R + c.G - (2 * c.B));
                await EscapeUntilAsync(() => !overlay.OptionsCard.IsVisible, 2);
                await InputDriver.DragAsync(At(10, 156), At(168, 156), steps: 20);
                await InputDriver.KeysAsync((byte)'V');
                await InputDriver.ClickAsync(At(-262, 336));
                if (overlay.ColorButton is { } colorButton)
                {
                    await InputDriver.ClickAsync(Center(colorButton));
                    var add = Descendants<System.Windows.Controls.Button>(overlay.OptionsHost)
                        .FirstOrDefault(b => System.Windows.Automation.AutomationProperties.GetName(b) == "Pick any color");
                    if (add is not null)
                    {
                        await InputDriver.ClickAsync(Center(add));
                    }

                    await RestMouseAsync(At(700, 700));
                }

                await Chapter(); // 6: save, copy, share
                await EscapeUntilAsync(() => !overlay.OptionsCard.IsVisible, 3); // the picker, then the panel; the tool stays
                if (!overlay.IsVisible)
                {
                    return check.Result("the overlay closed before Save");
                }

                await InputDriver.ClickAsync(Center(overlay.SaveButton));
                await RestMouseAsync(At(700, 700));
                check.Expect(await WaitUntil(() => overlay.OutputCard.IsVisible, TimeSpan.FromSeconds(1)), "Save shows its options");
                await Hold(); // the options stay up while the line is spoken
            }
            finally
            {
                coordinator.Cancel();
                await Task.Delay(400);
            }

            var scrolling = new CaptureCoordinator();
            CaptureResult? result = null;
            scrolling.Completed += (_, r) => result = r;
            try
            {
                await Chapter(); // 7: scrolling capture
                scrolling.Start(new AppSettings());
                await Task.Delay(900);
                var overlay = Overlays().FirstOrDefault(o => o.Monitor.IsPrimary);
                if (overlay is not null)
                {
                    await InputDriver.DragAsync(At(-660, 96), At(660, bottom - 4), steps: 30);
                    var area = overlay.SelectedArea;
                    await InputDriver.KeysAsync(InputDriver.Down);
                    check.Expect(await WaitUntil(() => overlay.IsCapturingLive, TimeSpan.FromSeconds(3)), "↓ starts the scrolling capture");
                    var outside = OutsidePoint(overlay, area);
                    for (int turn = 0; turn < 14 && overlay.IsCapturingLive && HasForeground(overlay); turn++)
                    {
                        await InputDriver.WheelAsync(outside, -InputDriver.Notch);
                        await Task.Delay(330);
                    }

                    await Hold(); // the live preview grows while the line is spoken
                    if (overlay.IsCapturingLive && HasForeground(overlay))
                    {
                        await FinishCaptureAsync(overlay); // Enter: the long screenshot
                    }

                    check.Expect(await WaitUntil(() => result is not null, TimeSpan.FromSeconds(10)), "Enter finishes the long screenshot");
                    if (result is not null)
                    {
                        Save(result.Image, folder, "long.png"); // shown over chapter 8 when the video is put together
                    }
                }

                await Chapter(); // 8: the long screenshot
                await Task.Delay(400);
            }
            finally
            {
                scrolling.Cancel();
                await Task.Delay(400);
            }

            double finish = starts[^1] + lengths[^1] + 0.8;
            while (clock.Elapsed.TotalSeconds < finish)
            {
                await Task.Delay(30);
            }

            recorder.Stop(clock.Elapsed.TotalSeconds);
            File.WriteAllLines(Path.Combine(folder, "chapters.txt"), starts.Select(s => s.ToString("0.000", System.Globalization.CultureInfo.InvariantCulture)));
            check.Expect(starts.Count == lengths.Count, $"{starts.Count} chapters for {lengths.Count} lines");
            return check.Result($"recorded {clock.Elapsed.TotalSeconds:0.0} s of the page ({page.Width}×{page.Height} px).");
        });

    /// <summary>Records one screen rectangle at 25 frames a second into an MP4 through ffmpeg (frames on time, repeated if late).</summary>
    private sealed class PageRecorder : IDisposable
    {
        private const int Fps = 25;
        private readonly Process _ffmpeg;
        private readonly Thread _thread;
        private readonly PixelRect _area;
        private readonly Stopwatch _clock = Stopwatch.StartNew();
        private volatile bool _stop;
        private double _until = double.MaxValue;

        public PageRecorder(string ffmpeg, PixelRect area, string output)
        {
            _area = area with { Width = area.Width & ~1, Height = area.Height & ~1 }; // even sizes for H.264
            var start = new ProcessStartInfo(ffmpeg) { UseShellExecute = false, RedirectStandardInput = true, RedirectStandardError = true, CreateNoWindow = true };
            foreach (var a in new[] { "-y", "-f", "rawvideo", "-pix_fmt", "bgra", "-s", $"{_area.Width}x{_area.Height}", "-r", $"{Fps}", "-i", "-", "-c:v", "libx264", "-preset", "veryfast", "-crf", "18", "-pix_fmt", "yuv420p", output })
            {
                start.ArgumentList.Add(a);
            }

            _ffmpeg = Process.Start(start)!;
            _ffmpeg.ErrorDataReceived += (_, _) => { };
            _ffmpeg.BeginErrorReadLine();
            _thread = new Thread(Run) { IsBackground = true, Name = "video recorder" };
            _thread.Start();
        }

        public void Stop(double seconds)
        {
            _until = _clock.Elapsed.TotalSeconds;
            _stop = true;
            _thread.Join();
            _ffmpeg.StandardInput.Close();
            _ffmpeg.WaitForExit(60000);
        }

        public void Dispose()
        {
            if (!_stop)
            {
                _stop = true;
                _thread.Join();
                _ffmpeg.StandardInput.Close();
                _ffmpeg.WaitForExit(60000);
            }

            _ffmpeg.Dispose();
        }

        private void Run()
        {
            var output = _ffmpeg.StandardInput.BaseStream;
            byte[] bytes = new byte[_area.Width * _area.Height * 4];
            long written = 0;
            while (!_stop)
            {
                var frame = ScreenCapture.Capture(_area);
                MemoryMarshal.AsBytes(frame.Pixels).CopyTo(bytes);
                long due = (long)(_clock.Elapsed.TotalSeconds * Fps) + 1;
                for (; written < due; written++)
                {
                    output.Write(bytes);
                }

                double next = (double)written / Fps;
                int wait = (int)((next - _clock.Elapsed.TotalSeconds) * 1000);
                if (wait > 0)
                {
                    Thread.Sleep(wait);
                }
            }
        }
    }
}
