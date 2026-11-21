using System;
using System.Threading;
using ProjectVita.UI;
using TMPro;
using UnityEngine;

namespace ProjectVita.Exploration
{
    /// <summary>
    /// 장소 이동 연출: 화면이 어두워지고 가운데에 "이동 중 — 장소" + 차오르는 막대. 어두운 동안 배경을 바꾼다.
    /// 어둠(Dim)의 진하기는 씬의 Dim 이미지 알파로 정한다. 오브젝트는 켜 둔 채로 알파만 바꾼다.
    /// </summary>
    public sealed class ExplorationTravelFx : MonoBehaviour
    {
        [Tooltip("어둠 + 글자 + 막대 전체")]
        [SerializeField] CanvasGroup group;
        [SerializeField] TMP_Text text;
        [Tooltip("왼쪽 기준(pivot x = 0)으로 가로 크기가 0 → 1로 차오른다")]
        [SerializeField] RectTransform fill;

        [SerializeField] float barTime = 1.1f;
        [SerializeField] float fadeTime = 0.3f;
        [Tooltip("배경을 바꾸기 시작하는 시점 (초). 화면이 다 어두워진 뒤로 둔다")]
        [SerializeField] float swapAt = 0.35f;

        public bool IsPlaying { get; private set; }

        void Awake()
        {
            group.alpha = 0f;
            group.blocksRaycasts = false;
        }

        /// <summary>연출을 재생한다. 화면이 어두운 동안 swap(배경 바꾸기 등)을 기다린다.</summary>
        public async Awaitable Play(string message, Func<Awaitable> swap, CancellationToken token)
        {
            IsPlaying = true;
            group.blocksRaycasts = true; // 이동 중에는 클릭을 막는다
            text.text = message;
            fill.localScale = new Vector3(0f, 1f, 1f);
            try
            {
                var bar = UIAnim.Run(barTime, t => fill.localScale = new Vector3(UIAnim.EaseInOut(t), 1f, 1f), token);
                await UIAnim.Run(fadeTime, t => group.alpha = UIAnim.EaseOut(t), token);
                if (swapAt > fadeTime) await UIAnim.Run(0f, _ => { }, token, swapAt - fadeTime);
                if (token.IsCancellationRequested) return;
                if (swap != null) await swap();
                await bar;
                await UIAnim.Run(fadeTime, t => group.alpha = 1f - UIAnim.EaseIn(t), token);
            }
            finally
            {
                if (this != null)
                {
                    group.alpha = 0f;
                    group.blocksRaycasts = false;
                }
                IsPlaying = false;
            }
        }
    }
}
