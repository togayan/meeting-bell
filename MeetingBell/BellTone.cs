// 内蔵のベル音。音源ファイルを使わず、減衰するサイン波を重ねて合成する
static class BellTone
{
    private const double Seconds = 2.5;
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

    // ステレオ（左右同じ）の float サンプル列を返す
    public static float[] Make(int rate)
    {
        int frames = (int)(rate * Seconds);
        var mono = new double[frames];
        double max = 0;
        for (int i = 0; i < frames; i++)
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
            v *= Math.Min(1, t / AttackSec) * Math.Min(1, (Seconds - t) / FadeOutSec);
            mono[i] = v;
            max = Math.Max(max, Math.Abs(v));
        }

        var data = new float[frames * 2];
        for (int i = 0; i < frames; i++)
            data[2 * i] = data[2 * i + 1] = (float)(mono[i] / max * Peak);
        return data;
    }
}
