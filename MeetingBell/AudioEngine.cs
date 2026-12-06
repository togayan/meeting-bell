using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

// マイクの声とベル音を混ぜて、出力先（CABLE Input）へ流す
class AudioEngine : IDisposable
{
    private WasapiCapture? _capture;
    private WasapiOut? _output;
    private MixingSampleProvider? _mixer;
    private VolumeSampleProvider? _micVolume;
    private int _rate;
    private float[] _bell = Array.Empty<float>();
    private float _micGain = 1f;
    private float _bellGain = 1f;

    public bool IsRunning => _output != null;

    // ベル音の WAV / MP3 のパス。null または存在しないときは仮のベル音を使う
    public string? BellFile { get; set; }

    public float MicGain
    {
        get => _micGain;
        set
        {
            _micGain = value;
            if (_micVolume != null)
                _micVolume.Volume = value;
        }
    }

    public float BellGain
    {
        get => _bellGain;
        set => _bellGain = value;
    }

    public void Start(MMDevice mic, MMDevice outDevice)
    {
        Stop();

        var format = outDevice.AudioClient.MixFormat;
        if (format.Channels != 2)
            throw new InvalidOperationException("出力先はステレオ（2ch）である必要があります。");
        _rate = format.SampleRate;
        _bell = LoadBell(BellFile, _rate);

        _capture = new WasapiCapture(mic);
        var micBuffer = new BufferedWaveProvider(_capture.WaveFormat)
        {
            BufferDuration = TimeSpan.FromSeconds(2),
            DiscardOnBufferOverflow = true
        };
        _capture.DataAvailable += (s, e) => micBuffer.AddSamples(e.Buffer, 0, e.BytesRecorded);

        _micVolume = new VolumeSampleProvider(ToOutputFormat(micBuffer.ToSampleProvider(), _rate))
        {
            Volume = _micGain
        };

        _mixer = new MixingSampleProvider(WaveFormat.CreateIeeeFloatWaveFormat(_rate, 2))
        {
            ReadFully = true
        };
        _mixer.AddMixerInput(_micVolume);

        _output = new WasapiOut(outDevice, AudioClientShareMode.Shared, true, 100);
        _output.Init(_mixer.ToWaveProvider());

        _capture.StartRecording();
        _output.Play();
    }

    public void PlayBell()
    {
        if (_mixer == null)
            return;
        var source = new ArrayProvider(_bell, WaveFormat.CreateIeeeFloatWaveFormat(_rate, 2));
        _mixer.AddMixerInput(new VolumeSampleProvider(source) { Volume = _bellGain });
    }

    public void Stop()
    {
        _output?.Stop();
        _capture?.StopRecording();
        _output?.Dispose();
        _capture?.Dispose();
        _output = null;
        _capture = null;
        _mixer = null;
        _micVolume = null;
    }

    public void Dispose() => Stop();

    // ベル音を、出力と同じ形式（ステレオ・float）のサンプル列にする
    private static float[] LoadBell(string? path, int rate)
    {
        if (!string.IsNullOrEmpty(path) && File.Exists(path))
        {
            using var reader = new AudioFileReader(path);
            ISampleProvider sp = ToOutputFormat(reader, rate);
            var all = new List<float>();
            var buf = new float[rate * 2];
            int n;
            while ((n = sp.Read(buf, 0, buf.Length)) > 0)
                all.AddRange(buf.AsSpan(0, n).ToArray());
            return all.ToArray();
        }
        return MakeBellTone(rate);
    }

    private static ISampleProvider ToOutputFormat(ISampleProvider src, int rate)
    {
        ISampleProvider sp = src;
        // 3ch 以上のマイク（マイクアレイ等）は、先に1チャンネルにまとめる
        if (sp.WaveFormat.Channels > 2)
            sp = new ToMono(sp);
        if (sp.WaveFormat.SampleRate != rate)
            sp = new WdlResamplingSampleProvider(sp, rate);
        if (sp.WaveFormat.Channels == 1)
            sp = new MonoToStereoSampleProvider(sp);
        return new FixedFormat(sp, WaveFormat.CreateIeeeFloatWaveFormat(rate, 2));
    }

    // 仮のベル音（880Hz + 1760Hz、減衰、3秒）
    private static float[] MakeBellTone(int rate)
    {
        int frames = rate * 3;
        var data = new float[frames * 2];
        for (int i = 0; i < frames; i++)
        {
            double t = (double)i / rate;
            double env = Math.Exp(-t * 2.0);
            float v = (float)(0.4 * env * (Math.Sin(2 * Math.PI * 880 * t) + 0.5 * Math.Sin(2 * Math.PI * 1760 * t)));
            data[2 * i] = v;
            data[2 * i + 1] = v;
        }
        return data;
    }
}

// 配列を一度だけ流すプロバイダ。終わると 0 を返し、ミキサーから外れる。
class ArrayProvider : ISampleProvider
{
    private readonly float[] _data;
    private int _pos;

    public ArrayProvider(float[] data, WaveFormat format)
    {
        _data = data;
        WaveFormat = format;
    }

    public WaveFormat WaveFormat { get; }

    public int Read(float[] buffer, int offset, int count)
    {
        int n = Math.Min(count, _data.Length - _pos);
        Array.Copy(_data, _pos, buffer, offset, n);
        _pos += n;
        return n;
    }
}

// 複数チャンネルの音を平均して1チャンネルにするプロバイダ。
class ToMono : ISampleProvider
{
    private readonly ISampleProvider _src;
    private readonly int _channels;
    private float[] _tmp = Array.Empty<float>();

    public ToMono(ISampleProvider src)
    {
        _src = src;
        _channels = src.WaveFormat.Channels;
        WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(src.WaveFormat.SampleRate, 1);
    }

    public WaveFormat WaveFormat { get; }

    public int Read(float[] buffer, int offset, int count)
    {
        int needed = count * _channels;
        if (_tmp.Length < needed)
            _tmp = new float[needed];

        int read = _src.Read(_tmp, 0, needed);
        int frames = read / _channels;
        for (int f = 0; f < frames; f++)
        {
            float sum = 0f;
            for (int c = 0; c < _channels; c++)
                sum += _tmp[f * _channels + c];
            buffer[offset + f] = sum / _channels;
        }
        return frames;
    }
}

// 形式を明示して揃えるラッパー。
class FixedFormat : ISampleProvider
{
    private readonly ISampleProvider _src;

    public FixedFormat(ISampleProvider src, WaveFormat format)
    {
        if (src.WaveFormat.SampleRate != format.SampleRate || src.WaveFormat.Channels != format.Channels)
            throw new InvalidOperationException($"形式が違います: 入力={src.WaveFormat}, 期待={format}");
        _src = src;
        WaveFormat = format;
    }

    public WaveFormat WaveFormat { get; }

    public int Read(float[] buffer, int offset, int count) => _src.Read(buffer, offset, count);
}
