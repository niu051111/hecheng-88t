using System;
using UnityEngine;

namespace HeChengDaFeiYu
{
    /// <summary>
    /// Replace SimulatedRewardedAd with the Douyin mini-game rewarded-video SDK
    /// in a platform build. Gameplay only depends on this interface.
    /// </summary>
    public interface IRewardedAdProvider
    {
        void Show(Action onReward, Action onFail);
    }

    public sealed class SimulatedRewardedAd : IRewardedAdProvider
    {
        private readonly MonoBehaviour host;
        public SimulatedRewardedAd(MonoBehaviour host) { this.host = host; }

        public void Show(Action onReward, Action onFail)
        {
            host.StartCoroutine(Play(onReward));
        }

        private System.Collections.IEnumerator Play(Action onReward)
        {
            Debug.Log("[模拟激励广告] 播放 5 秒，正式版替换为抖音激励视频 SDK");
            float oldTimeScale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(5f);
            Time.timeScale = oldTimeScale;
            onReward?.Invoke();
        }
    }
}
