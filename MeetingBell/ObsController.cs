using OBSWebsocketDotNet;

// OBS WebSocket 経由で、仮想カメラの開始と停止を行う
class ObsController : IDisposable
{
    private OBSWebsocket? _obs;

    public bool IsConnected => _obs?.IsConnected ?? false;

    public string Connect(string url, string password)
    {
        try
        {
            _obs?.Disconnect();
            _obs = new OBSWebsocket();
            _obs.ConnectAsync(url, password);

            // 接続完了まで最大3秒待つ
            for (int i = 0; i < 30 && !_obs.IsConnected; i++)
                Thread.Sleep(100);

            return _obs.IsConnected ? "OBS に接続しました。" : "OBS に接続できませんでした。WebSocket とパスワードを確認してください。";
        }
        catch (Exception ex)
        {
            return "OBS 接続エラー: " + ex.Message;
        }
    }

    public string StartVirtualCam()
    {
        if (_obs == null || !_obs.IsConnected)
            return "先に OBS に接続してください。";
        _obs.StartVirtualCam();
        return "仮想カメラを開始しました。";
    }

    public string StopVirtualCam()
    {
        if (_obs == null || !_obs.IsConnected)
            return "OBS に接続していません。";
        _obs.StopVirtualCam();
        return "仮想カメラを停止しました。";
    }

    public void Dispose()
    {
        _obs?.Disconnect();
    }
}
