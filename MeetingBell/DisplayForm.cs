using System.Drawing;
using System.Windows.Forms;

// 残り時間を大きく表示する画面。OBS のウィンドウキャプチャで映す。
class DisplayForm : Form
{
    private readonly TimerModel _model;
    private readonly Label _phaseLabel;
    private readonly Label _timeLabel;
    private readonly System.Windows.Forms.Timer _tick;

    public DisplayForm(TimerModel model)
    {
        _model = model;

        Text = "会議タイマー";
        BackColor = Color.Black;
        ClientSize = new Size(1280, 720);

        _timeLabel = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.White,
            Font = new Font("Yu Gothic UI", 160, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };
        _phaseLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 150,
            ForeColor = Color.White,
            Font = new Font("Yu Gothic UI", 60, FontStyle.Bold),
            TextAlign = ContentAlignment.MiddleCenter
        };
        // Fill を先に追加してから Top を追加すると、上端に段階名、残りに時刻が並ぶ
        Controls.Add(_timeLabel);
        Controls.Add(_phaseLabel);

        _tick = new System.Windows.Forms.Timer { Interval = 200 };
        _tick.Tick += (s, e) => UpdateLabels();
        _tick.Start();
        UpdateLabels();
    }

    private void UpdateLabels()
    {
        var (phase, remain) = TimerStatus.Get(_model);
        _phaseLabel.Text = phase;
        _timeLabel.Text = TimerStatus.Format(remain);
        // 超過中（マイナス表示）は赤くする
        _timeLabel.ForeColor = remain < 0 ? Color.Red : Color.White;
    }
}

// 段階と残り秒数を計算する（操作画面と表示画面で共通）
static class TimerStatus
{
    public static (string phase, double remainSec) Get(TimerModel model)
    {
        double elapsed = model.Clock.Elapsed.TotalSeconds;
        if (elapsed < model.PresentSec)
            return ("発表中", model.PresentSec - elapsed);
        if (elapsed < model.EndSec)
            return ("質疑応答", model.EndSec - elapsed);
        // 終了後は負の値になり、超過した時間を示す
        return ("終了", model.EndSec - elapsed);
    }

    // 残りが正なら切り上げて表示、負なら超過分をマイナスで表示
    public static string Format(double remainSec)
    {
        if (remainSec >= 0)
        {
            int s = (int)Math.Ceiling(remainSec);
            return $"{s / 60:D2}:{s % 60:D2}";
        }
        int over = (int)Math.Ceiling(-remainSec);
        return $"-{over / 60:D2}:{over % 60:D2}";
    }
}
