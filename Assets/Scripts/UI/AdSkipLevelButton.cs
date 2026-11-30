using main.level;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 「看广告跳过本关」按钮。
/// 流程：点击 → 弹出 <see cref="AdConfirm"/> 确认框 → 播完抖音激励视频 → 关卡进度 +1 并重新加载到下一关。
///
/// 说明：游戏里的「星光」（CoinsData.totalCoins）目前没有任何消耗途径，
/// 所以原来的「看广告发 1000 星光」对玩家没有实际收益，这里改为直接跳过本关。
///
/// 用法：挂在带 Button 的物体上即可，不需要额外赋值（进度存档自动从 GameManager 取）。
/// </summary>
[RequireComponent(typeof(Button))]
public class AdSkipLevelButton : MonoBehaviour
{
    [Tooltip("关卡存档（Levels Data.asset）。留空则自动使用 GameManager 上的那一份")]
    [SerializeField] private LevelsData levelsData;

    private Button _button;

    /// <summary>防止连点：一次广告流程未结束前不再响应点击。</summary>
    private bool _isPlaying;

    private void Awake()
    {
        _button = GetComponent<Button>();
        if (_button == null)
        {
            Debug.LogError("[广告] AdSkipLevelButton 所在物体没有 Button 组件，按钮无法点击");
        }
    }

    private void OnEnable()
    {
        if (_button == null)
        {
            _button = GetComponent<Button>();
        }

        if (_button != null)
        {
            _button.onClick.RemoveListener(OnClick);
            _button.onClick.AddListener(OnClick);
        }
    }

    private void OnDisable()
    {
        if (_button != null)
        {
            _button.onClick.RemoveListener(OnClick);
        }
    }

    /// <summary>点击入口（也可以直接拖到 Button 的 OnClick 上）。</summary>
    public void OnClick()
    {
        if (_isPlaying)
        {
            Debug.Log("[广告] 上一次广告流程还没结束，忽略本次点击");
            return;
        }

        _isPlaying = true;
        Debug.Log("[广告] 打开跳过本关确认框");

        // 看完 → 跳过本关；中途关闭或广告失败 → 复位，允许再次点击
        AdConfirm.Show(SkipCurrentLevel, 0, ResetState);
    }

    /// <summary>激励视频播放完成：推进关卡进度并加载下一关。</summary>
    private void SkipCurrentLevel()
    {
        _isPlaying = false;

        LevelsData data = levelsData != null
            ? levelsData
            : (GameManager.Instance != null ? GameManager.Instance.levelsData : null);

        if (data == null)
        {
            Debug.LogError("[广告] 取不到关卡存档（LevelsData），无法跳过本关");
            return;
        }

        // 已通关时 MakeCompleted 里已经推进过一次进度，避免重复 +1；
        // 未开始 / 失败 / 游戏中，都算作本关跳过，正常推进。
        if (!GameManager.isCompleted)
        {
            data.OnWin();
        }

        Debug.Log("[广告] 跳过本关，下一关 ID：" + data.idLevel);
        GameScenes.ReloadScene();
    }

    /// <summary>玩家关掉了确认框，或者广告加载/播放失败。</summary>
    private void ResetState()
    {
        _isPlaying = false;
        Debug.Log("[广告] 未跳过本关（取消或广告失败），可重新点击");
    }
}
