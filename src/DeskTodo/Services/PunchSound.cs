using System.IO;
using System.Windows.Media;

namespace DeskTodo.Services;

/// <summary>程式產生的打擊音效（不需要額外音檔），用多個播放器輪流播，連點時聲音才不會被截斷。</summary>
public sealed class PunchSound
{
    private static PunchSound? _shared;

    /// <summary>整個程式共用一組播放器；關掉再開沙包不會一直多開播放器、也不會重寫正在使用的音檔。</summary>
    public static PunchSound Shared => _shared ??= new PunchSound();

    private readonly MediaPlayer[] _players = new MediaPlayer[6];
    private int _next;
    private readonly bool _ok;

    private PunchSound()
    {
        try
        {
            var path = Path.Combine(Path.GetTempPath(), $"DeskTodo-punch-{Environment.ProcessId}.wav");
            File.WriteAllBytes(path, MakeWav());
            for (var i = 0; i < _players.Length; i++)
            {
                _players[i] = new MediaPlayer { Volume = 0.6 };
                _players[i].Open(new Uri(path));
            }
            _ok = true;
        }
        catch (Exception ex)
        {
            Log.Error("準備沙包音效失敗（沙包仍可使用，只是沒有聲音）", ex);
        }
    }

    /// <param name="pitch">連擊越高，聲音越高。</param>
    public void Play(double pitch = 1.0)
    {
        if (!_ok) return;
        var p = _players[_next];
        _next = (_next + 1) % _players.Length;
        p.SpeedRatio = Math.Clamp(pitch, 0.8, 1.8);
        p.Position = TimeSpan.Zero;
        p.Play();
    }

    /// <summary>低頻「咚」+ 一點雜訊，0.18 秒，指數衰減。</summary>
    private static byte[] MakeWav()
    {
        const int rate = 22050;
        var n = (int)(rate * 0.18);
        var rnd = new Random(7);
        using var ms = new MemoryStream();
        using var w = new BinaryWriter(ms);
        w.Write("RIFF"u8); w.Write(36 + n * 2); w.Write("WAVE"u8);
        w.Write("fmt "u8); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write("data"u8); w.Write(n * 2);
        for (var i = 0; i < n; i++)
        {
            var t = (double)i / rate;
            var freq = 140 - 80 * t / 0.18;                 // 音高往下掉
            var thump = Math.Sin(2 * Math.PI * freq * t) * Math.Exp(-t * 22);
            var noise = (rnd.NextDouble() * 2 - 1) * Math.Exp(-t * 60) * 0.5;
            var s = Math.Clamp((thump + noise) * 0.9, -1, 1);
            w.Write((short)(s * short.MaxValue));
        }
        return ms.ToArray();
    }
}
