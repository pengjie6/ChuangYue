using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace main.ui
{
    /// <summary>
    /// 插屏广告自动挂接（纯新增文件，不改动任何现有代码与场景）。
    /// 通过 RuntimeInitializeOnLoadMethod 在游戏启动时自动创建挂接器，覆盖三个触发点：
    ///
    /// 1. 游戏重开：自动给绑定了 PanelPlay.ReloadScene / PanelLose.ReloadScene /
    ///    MainCanvasManager.ReloadScene / Next 的按钮追加插屏广告调用（点重开 → 播插屏）。
    /// 2. 点击设置：自动给绑定了 SettingsView.Show / SwitchPanel 的按钮（设置打开按钮）
    ///    追加插屏广告调用。
    /// 3. 游戏通关：自动检测 PanelWin（通关面板）显示，显示约 1 秒后播放插屏广告。
    ///    面板上的 NextLevel 按钮也作为兜底挂接（受平台 30 秒频控，通常不会重复展示）。
    ///
    /// 频控（广告模块启动 15 秒内不可展示、两次展示间隔 ≥ 30 秒）由
    /// TikTokPlatform.ShowInterstitialAd 内部统一兜底，这里不重复限制。
    /// 启动约 16 秒后会预加载一次插屏，保证第一次真实触发时广告已就绪。
    /// </summary>
    public static class InterstitialAdHooks
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Boot()
        {
            var go = new GameObject("[InterstitialAdHooks]");
            Object.DontDestroyOnLoad(go);
            go.AddComponent<InterstitialAdHookRunner>();
        }
    }

    public class InterstitialAdHookRunner : MonoBehaviour
    {
        /// <summary>通关面板显示后多少秒播插屏（给星级动画留点时间）</summary>
        private const float WinPanelAdDelay = 1f;

        /// <summary>启动后多少秒预加载插屏（抖音要求广告模块启动 15 秒内不能操作插屏）</summary>
        private const float PreloadDelay = 16f;

        /// <summary>通关面板激活轮询间隔</summary>
        private const float WinPanelPollInterval = 0.3f;

        private readonly HashSet<Button> wiredButtons = new HashSet<Button>();
        private PanelWin winPanel;
        private bool winAdShownThisShow;

        private void Awake()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
            StartCoroutine(PreloadInterAd());
            RefreshHooks();
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        // 场景重载（重开/下一关都会走 Loading 场景）后按钮和面板都是新实例，
        // 等一帧让场景对象初始化完再重新挂接
        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            wiredButtons.RemoveWhere(b => b == null);
            StartCoroutine(RefreshHooksNextFrame());
        }

        private IEnumerator RefreshHooksNextFrame()
        {
            yield return null;
            RefreshHooks();
        }

        private void RefreshHooks()
        {
            WireButtons();
            FindWinPanel();
        }

        #region 按钮挂接（重开 / 设置）

        private void WireButtons()
        {
            foreach (Button btn in Resources.FindObjectsOfTypeAll<Button>())
            {
                // 排除 prefab 资源里的按钮，只处理场景中的实例
                if (btn == null || wiredButtons.Contains(btn) || !btn.gameObject.scene.IsValid())
                    continue;

                var onClick = btn.onClick;
                bool shouldWire = false;

                int count = onClick.GetPersistentEventCount();
                for (int i = 0; i < count; i++)
                {
                    Object target = onClick.GetPersistentTarget(i);
                    string method = onClick.GetPersistentMethodName(i);
                    if (target == null)
                        continue;

                    // 重开类按钮：局内重开 / 失败重开 / 通关面板的下一关（兜底）
                    if ((target is PanelPlay || target is PanelLose ||
                         target is MainCanvasManager || target is PanelWin) &&
                        (method == "ReloadScene" || method == "Next" || method == "NextLevel"))
                    {
                        shouldWire = true;
                        break;
                    }

                    // 设置打开按钮
                    if (target is SettingsView &&
                        (method == "Show" || method == "SwitchPanel"))
                    {
                        shouldWire = true;
                        break;
                    }
                }

                if (shouldWire)
                {
                    wiredButtons.Add(btn);
                    btn.onClick.AddListener(ShowInterAd);
                    Debug.Log($"[插屏挂接] 已挂接按钮：{GetPath(btn.transform)}");
                }
            }
        }

        private void ShowInterAd()
        {
            if (AdManager.Instance == null)
            {
                Debug.LogWarning("[插屏挂接] AdManager 不存在，跳过插屏");
                return;
            }

            Debug.Log("[插屏挂接] 触发插屏广告");
            AdManager.Instance.ShowInterstitialAd();
        }

        #endregion

        #region 通关面板检测

        private void FindWinPanel()
        {
            winPanel = null;
            foreach (PanelWin p in Resources.FindObjectsOfTypeAll<PanelWin>())
            {
                if (p != null && p.gameObject.scene.IsValid())
                {
                    winPanel = p;
                    break;
                }
            }

            winAdShownThisShow = false;

            if (winPanel == null)
                Debug.LogWarning("[插屏挂接] 场景中未找到 PanelWin，通关插屏不会触发");
            else
                StartCoroutine(WatchWinPanel());
        }

        private IEnumerator WatchWinPanel()
        {
            while (winPanel != null)
            {
                bool active = winPanel.gameObject.activeInHierarchy;

                if (!winAdShownThisShow && active)
                {
                    // 通关面板刚显示，稍等片刻让星级/奖励动画先播
                    winAdShownThisShow = true;
                    yield return new WaitForSeconds(WinPanelAdDelay);
                    Debug.Log("[插屏挂接] 检测到通关面板，播放插屏广告");
                    ShowInterAd();
                }
                else if (winAdShownThisShow && !active)
                {
                    winAdShownThisShow = false;
                }

                yield return new WaitForSeconds(WinPanelPollInterval);
            }
        }

        #endregion

        // 预加载：此时插屏未加载完，TikTokPlatform 只会创建实例并拉取广告、不会真正展示，
        // 这样第一次真实触发（重开/设置/通关）时广告已就绪可直接展示
        private IEnumerator PreloadInterAd()
        {
            yield return new WaitForSecondsRealtime(PreloadDelay);
            if (AdManager.Instance != null)
            {
                Debug.Log("[插屏挂接] 预加载插屏广告");
                AdManager.Instance.ShowInterstitialAd();
            }
        }

        private static string GetPath(Transform t)
        {
            string path = t.name;
            while (t.parent != null)
            {
                t = t.parent;
                path = t.name + "/" + path;
            }
            return path;
        }
    }
}
