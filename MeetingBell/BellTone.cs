// 内蔵のベル音。音源ファイルを使わず、減衰するサイン波を重ねて合成する
static class BellTone
{
    public const int MaxStrikes = 3;

    private const double StrikeSec = 2.5;    // 1回分の長さ
    private const double IntervalSec = 0.4;  // 続けて打つときの間隔
    private const double BaseHz = 1270;
    private const double AttackSec = 0.002;
    private const double FadeOutSec = 0.3;
    private const float Peak = 0.5f; // 声と混ぜても割れにくいように余裕を残す

    // 基音に対する周波数比、音量、減衰の速さ（大きいほど早く消える）。
    // 整数倍でない成分が金属らしい響きを、わずかにずらした成分がゆらぎを作る
    private static readonly (double Ratio, double Amp, double Decay)[] Partials =
    {
        (1.000, 0.12, 2.2),
        (1.016, 0.06, 2.2),
        (2.583, 0.31, 2.5),
        (2.587, 0.31, 2.4),
        (4.600, 0.67, 3.4),
        (4.605, 0.12, 3.4),
        (7.000, 1.00, 6.0),
        (9.700, 0.80, 15.0),
    };

    // strikes 回続けて打つ音を、ステレオ（左右同じ）の float サンプル列で返す
    public static float[] Make(int rate, int strikes)
    {
        double[] one = MakeStrike(rate);
        int interval = (int)(rate * IntervalSec);
        int frames = one.Length + interval * (strikes - 1);

        // 前の余韻を残したまま、間隔をずらして重ねる
        var mono = new double[frames];
        for (int s = 0; s < strikes; s++)
            for (int i = 0; i < one.Length; i++)
                mono[s * interval + i] += one[i];
        double max = mono.Max(v => Math.Abs(v));

        var data = new float[frames * 2];
        for (int i = 0; i < frames; i++)
            data[2 * i] = data[2 * i + 1] = (float)(mono[i] / max * Peak);
        return data;
    }

    // 1回分の波形（音量は未調整）
    private static double[] MakeStrike(int rate)
    {
        var wave = new double[(int)(rate * StrikeSec)];
        for (int i = 0; i < wave.Length; i++)
        {
            double t = (double)i / rate;
            double v = 0;
            foreach (var (ratio, amp, decay) in Partials)
            {
                double hz = BaseHz * ratio;
                if (hz < rate / 2.0) // 低いサンプルレートでの折り返しノイズを防ぐ
                    v += amp * Math.Exp(-t * decay) * Math.Sin(2 * Math.PI * hz * t);
            }
            // 出だしと終わりのプチノイズを防ぐ
            wave[i] = v * Math.Min(1, t / AttackSec) * Math.Min(1, (StrikeSec - t) / FadeOutSec);
        }
        return wave;
    }
}
