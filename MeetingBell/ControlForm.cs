using System.Drawing;
using System.Windows.Forms;
using NAudio.CoreAudioApi;

// 操作画面: 設定・開始・停止・ベル・OBS の仮想カメラ
class ControlForm : Form
{
    private const string ObsUrl = "ws://127.0.0.1:4455";

    private readonly TimerModel _model = new TimerModel();
    private readonly AudioEngine _audio = new AudioEngine();
    private readonly ObsController _obsCtl = new ObsController();
    private readonly bool[] _fired = new bool[3];
    private readonly System.Windows.Forms.Timer _tick = new System.Windows.Forms.Timer { Interval = 100 };
    private DisplayForm? _display;
    private AppSettings _settings = new AppSettings();
    private bool _loaded;
    private bool _obsBusy;
    private bool _camOn;

    private readonly ComboBox _cmbMic = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
    private readonly ComboBox _cmbOut = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 420 };
    private readonly NumericUpDown _numPresent = new NumericUpDown { Minimum = 0, Maximum = 300, Value = 10, Width = 100 };
    private readonly NumericUpDown _numQa = new NumericUpDown { Minimum = 0, Maximum = 300, Value = 5, Width = 100 };
    private readonly TrackBar _trkMic = new TrackBar { Minimum = 0, Maximum = 200, Value = 100, TickFrequency = 50, Width = 420 };
    private readonly TrackBar _trkBell = new TrackBar { Minimum = 0, Maximum = 200, Value = 100, TickFrequency = 50, Width = 420 };
    private readonly Button _btnBellFile = new Button { Text = "選ぶ…", Width = 90, Height = 32 };
    private readonly Button _btnBellDefault = new Button { Text = "内蔵の音に戻す", Width = 130, Height = 32 };
    private readonly Label _lblBellFile = new Label { AutoSize = true, Text = "内蔵のベル音", Padding = new Padding(8, 8, 0, 0) };
    private readonly TextBox _txtObsPassword = new TextBox { UseSystemPasswordChar = true, Width = 220 };
    private readonly CheckBox _chkSavePw = new CheckBox { Text = "パスワードを保存する（この Windows ユーザーでのみ復号できます）", AutoSize = true, Checked = true };
    private readonly Button _btnObsStart = new Button { Text = "仮想カメラを開始", Width = 160, Height = 36 };
    private readonly Button _btnObsStop = new Button { Text = "仮想カメラを停止", Width = 160, Height = 36 };
    private readonly Label _lblObs = new Label { AutoSize = true };
    private readonly Button _btnStart = new Button { Text = "開始", Width = 110, Height = 42 };
    private readonly Button _btnStop = new Button { Text = "停止", Width = 110, Height = 42 };
    private readonly Button _btnReset = new Button { Text = "0に戻す", Width = 110, Height = 42 };
    private readonly Button _btnBell = new Button { Text = "ベルを鳴らす", Width = 140, Height = 42 };
    private readonly Button _btnDisplay = new Button { Text = "表示画面を開く", Width = 160, Height = 42 };
    private readonly Label _lblStatus = new Label { AutoSize = true, Font = new Font("Yu Gothic UI", 32, FontStyle.Bold) };
    private readonly Label _lblInfo = new Label { AutoSize = true };

    public ControlForm()
    {
        Text = "会議タイマー 操作";
        Font = new Font("Yu Gothic UI", 10);
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        StartPosition = FormStartPosition.CenterScreen;

        var table = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Padding = new Padding(14) };
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

        int row = 0;
        void AddRow(string label, Control control)
        {
            table.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Padding = new Padding(0, 8, 12, 0) }, 0, row);
            table.Controls.Add(control, 1, row);
            row++;
        }
        void AddFull(Control control)
        {
            table.Controls.Add(control, 0, row);
            table.SetColumnSpan(control, 2);
            row++;
        }

        AddRow("マイク", _cmbMic);
        AddRow("出力先（仮想ケーブル）", _cmbOut);
        AddRow("発表時間（分）", _numPresent);
        AddRow("質疑応答（分）", _numQa);
        AddRow("マイクの音量", _trkMic);
        AddRow("ベルの音量", _trkBell);
        var bellRow = new FlowLayoutPanel { AutoSize = true };
        bellRow.Controls.AddRange(new Control[] { _btnBellFile, _btnBellDefault, _lblBellFile });
        AddRow("ベル音（WAV/MP3）", bellRow);
        AddRow("OBS パスワード", _txtObsPassword);
        AddFull(_chkSavePw);
        var obsRow = new FlowLayoutPanel { AutoSize = true };
        obsRow.Controls.AddRange(new Control[] { _btnObsStart, _btnObsStop });
        AddRow("OBS 仮想カメラ", obsRow);
        AddFull(_lblObs);

        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = true };
        buttons.Controls.AddRange(new Control[] { _btnStart, _btnStop, _btnReset, _btnBell, _btnDisplay });
        AddFull(buttons);
        AddFull(_lblStatus);
        AddFull(_lblInfo);

        Controls.Add(table);

        // イベント
        _cmbMic.SelectedIndexChanged += (s, e) => { if (_loaded) ConnectAudio(); };
        _cmbOut.SelectedIndexChanged += (s, e) => { if (_loaded) ConnectAudio(); };
        _numPresent.ValueChanged += (s, e) => UpdateModel();
        _numQa.ValueChanged += (s, e) => UpdateModel();
        _trkMic.ValueChanged += (s, e) => _audio.MicGain = _trkMic.Value / 100f;
        _trkBell.ValueChanged += (s, e) => _audio.BellGain = _trkBell.Value / 100f;
        _btnBellFile.Click += (s, e) => PickBellFile();
        _btnBellDefault.Click += (s, e) => SetBellFile(null);
        _btnObsStart.Click += (s, e) => StartObsCam();
        _btnObsStop.Click += (s, e) => StopObsCam();

        _btnStart.Click += (s, e) => { _model.Clock.Start(); UpdateButtons(); };
        _btnStop.Click += (s, e) => { _model.Clock.Stop(); UpdateButtons(); };
        _btnReset.Click += (s, e) =>
        {
            _model.Clock.Reset();
            ResetBells();
            UpdateButtons();
        };
        _btnBell.Click += (s, e) =>
        {
            _audio.PlayBell();
            _lblInfo.Text = "ベルを鳴らしました。";
        };
        _btnDisplay.Click += (s, e) =>
        {
            if (_display == null || _display.IsDisposed)
                _display = new DisplayForm(_model);
            _display.Show();
            _display.BringToFront();
            UpdateButtons();
        };

        _tick.Tick += (s, e) => OnTick();

        ResetBells();
        UpdateButtons();

        FormClosing += (s, e) => SaveSettings();
        FormClosed += (s, e) =>
        {
            _tick.Stop();
            _display?.Dispose();
            _audio.Dispose();
            _obsCtl.Dispose();
        };
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        _settings = SettingsStore.Load();
        LoadDevices();
        ApplySettings();
        _loaded = true;
        ConnectAudio();
        _tick.Start();
        UpdateButtons();
    }

    // 保存された設定を画面に反映する
    private void ApplySettings()
    {
        _numPresent.Value = Math.Clamp(_settings.PresentMin, 0, 300);
        _numQa.Value = Math.Clamp(_settings.QaMin, 0, 300);
        _trkMic.Value = Math.Clamp(_settings.MicVolume, 0, 200);
        _trkBell.Value = Math.Clamp(_settings.BellVolume, 0, 200);
        _chkSavePw.Checked = _settings.SavePassword;
        _txtObsPassword.Text = SettingsStore.Unprotect(_settings.ObsPasswordProtected) ?? "";

        SelectById(_cmbMic, _settings.MicId);
        SelectById(_cmbOut, _settings.OutId);

        if (!string.IsNullOrEmpty(_settings.BellFile) && File.Exists(_settings.BellFile))
            SetBellFile(_settings.BellFile);
        else
        {
            string defaultBell = Path.Combine(AppContext.BaseDirectory, "bell.wav");
            if (File.Exists(defaultBell))
                SetBellFile(defaultBell);
        }

        _audio.MicGain = _trkMic.Value / 100f;
        _audio.BellGain = _trkBell.Value / 100f;
        UpdateModel();
    }

    private void SaveSettings()
    {
        _settings.PresentMin = (int)_numPresent.Value;
        _settings.QaMin = (int)_numQa.Value;
        _settings.MicId = (_cmbMic.SelectedItem as DeviceItem)?.Device.ID;
        _settings.OutId = (_cmbOut.SelectedItem as DeviceItem)?.Device.ID;
        _settings.MicVolume = _trkMic.Value;
        _settings.BellVolume = _trkBell.Value;
        _settings.BellFile = _audio.BellFile;
        _settings.SavePassword = _chkSavePw.Checked;
        _settings.ObsPasswordProtected = _chkSavePw.Checked ? SettingsStore.Protect(_txtObsPassword.Text) : null;
        try
        {
            SettingsStore.Save(_settings);
        }
        catch (Exception ex)
        {
            MessageBox.Show("設定の保存に失敗しました: " + ex.Message);
        }
    }

    // 操作できない状態のボタンを無効にする
    private void UpdateButtons()
    {
        bool running = _model.Clock.IsRunning;
        bool audioOn = _audio.IsRunning;
        bool displayOpen = _display != null && !_display.IsDisposed && _display.Visible;

        _btnStart.Enabled = !running;
        _btnStop.Enabled = running;
        _btnReset.Enabled = _model.Clock.Elapsed > TimeSpan.Zero;
        _btnBell.Enabled = audioOn;
        _btnBellDefault.Enabled = _audio.BellFile != null;
        _btnDisplay.Enabled = !displayOpen;
        _btnObsStart.Enabled = !_obsBusy && !_camOn;
        _btnObsStop.Enabled = !_obsBusy && _camOn;

        _numPresent.Enabled = !running;
        _numQa.Enabled = !running;
    }

    private void StartObsCam()
    {
        _obsBusy = true;
        UpdateButtons();
        _lblObs.Text = "OBS に接続しています…";
        string password = _txtObsPassword.Text;
        RunObsAsync(() =>
        {
            string m = _obsCtl.Connect(ObsUrl, password);
            if (_obsCtl.IsConnected)
                m = _obsCtl.StartVirtualCam();
            return m;
        }, "仮想カメラを開始しました", () => _camOn = true);
    }

    private void StopObsCam()
    {
        _obsBusy = true;
        UpdateButtons();
        RunObsAsync(() => _obsCtl.StopVirtualCam(), "仮想カメラを停止しました", () => _camOn = false);
    }

    // OBS との通信は別スレッドで行い、8秒で打ち切る
    private async void RunObsAsync(Func<string> work, string successPrefix, Action onSuccess)
    {
        var task = Task.Run(() =>
        {
            try
            {
                return work();
            }
            catch (Exception ex)
            {
                return "OBS の操作でエラー: " + ex.Message;
            }
        });

        var finished = await Task.WhenAny(task, Task.Delay(8000));
        if (finished == task)
        {
            _lblObs.Text = task.Result;
            if (task.Result.StartsWith(successPrefix))
                onSuccess();
        }
        else
        {
            _lblObs.Text = "OBS から応答がありません（8秒）。WebSocket の設定とパスワードを確認してください。";
        }
        _obsBusy = false;
        UpdateButtons();
    }

    private void PickBellFile()
    {
        using var dlg = new OpenFileDialog { Filter = "音声ファイル (*.wav;*.mp3)|*.wav;*.mp3", Title = "ベル音を選ぶ" };
        if (dlg.ShowDialog(this) == DialogResult.OK)
            SetBellFile(dlg.FileName);
    }

    // null を渡すと内蔵のベル音に戻す
    private void SetBellFile(string? path)
    {
        _audio.BellFile = path;
        _lblBellFile.Text = path == null ? "内蔵のベル音" : Path.GetFileName(path);
        if (_audio.IsRunning)
            ConnectAudio();
    }

    private void LoadDevices()
    {
        var enumerator = new MMDeviceEnumerator();

        foreach (var d in enumerator.EnumerateAudioEndPoints(DataFlow.Capture, DeviceState.Active))
            if (!d.FriendlyName.Contains("CABLE"))
                _cmbMic.Items.Add(new DeviceItem(d));

        foreach (var d in enumerator.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
            _cmbOut.Items.Add(new DeviceItem(d));

        // 既定値: マイクは通信用の既定、出力先は「CABLE Input」
        string defaultMicId = enumerator.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications).ID;
        SelectById(_cmbMic, defaultMicId);
        if (_cmbMic.SelectedIndex < 0 && _cmbMic.Items.Count > 0)
            _cmbMic.SelectedIndex = 0;

        for (int i = 0; i < _cmbOut.Items.Count; i++)
            if (_cmbOut.Items[i] is DeviceItem outItem && outItem.Device.FriendlyName.Contains("CABLE Input"))
                _cmbOut.SelectedIndex = i;
        if (_cmbOut.SelectedIndex < 0 && _cmbOut.Items.Count > 0)
            _cmbOut.SelectedIndex = 0;
    }

    // ID で一覧から選ぶ（見つからなければ変更しない）
    private static void SelectById(ComboBox box, string? id)
    {
        if (string.IsNullOrEmpty(id))
            return;
        for (int i = 0; i < box.Items.Count; i++)
        {
            if (box.Items[i] is DeviceItem item && item.Device.ID == id)
            {
                box.SelectedIndex = i;
                return;
            }
        }
    }

    private void ConnectAudio()
    {
        if (_cmbMic.SelectedItem is not DeviceItem mic || _cmbOut.SelectedItem is not DeviceItem outDevice)
            return;
        try
        {
            _audio.Start(mic.Device, outDevice.Device);
            _lblInfo.Text = $"音声: {mic.Device.FriendlyName} → {outDevice.Device.FriendlyName}";
        }
        catch (Exception ex)
        {
            _lblInfo.Text = "音声の接続に失敗しました: " + ex.Message;
        }
        UpdateButtons();
    }

    private void UpdateModel()
    {
        _model.PresentSec = (int)_numPresent.Value * 60;
        _model.EndSec = ((int)_numPresent.Value + (int)_numQa.Value) * 60;
    }

    private void ResetBells()
    {
        for (int i = 0; i < _fired.Length; i++)
            _fired[i] = _model.BellAt(i) < 0; // 発表が1分未満のときは1分前のベルを鳴らさない
    }

    private void OnTick()
    {
        double elapsed = _model.Clock.Elapsed.TotalSeconds;
        for (int i = 0; i < _fired.Length; i++)
        {
            if (!_fired[i] && elapsed >= _model.BellAt(i))
            {
                _fired[i] = true;
                _audio.PlayBell();
                _lblInfo.Text = $"ベル {i + 1}/3 を鳴らしました。";
            }
        }

        var (phase, remain) = TimerStatus.Get(_model);
        _lblStatus.Text = $"{phase}  残り {TimerStatus.Format(remain)}";
        UpdateButtons();
    }
}

// 一覧に表示する名前を持つ、デバイスのラッパー
class DeviceItem
{
    public DeviceItem(MMDevice device) => Device = device;
    public MMDevice Device { get; }
    public override string ToString() => Device.FriendlyName;
}
