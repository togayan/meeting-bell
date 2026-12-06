using System.Diagnostics;

// 操作画面と表示画面で共有する、タイマーの状態
class TimerModel
{
    public Stopwatch Clock { get; } = new Stopwatch();

    // 発表終了までの秒数、質疑応答終了までの秒数
    public int PresentSec { get; set; } = 600;
    public int EndSec { get; set; } = 900;

    // ベルの時刻（秒）: 0 = 発表終了の1分前, 1 = 発表終了, 2 = 質疑応答終了
    public int BellAt(int index) => index switch
    {
        0 => PresentSec - 60,
        1 => PresentSec,
        _ => EndSec
    };
}
