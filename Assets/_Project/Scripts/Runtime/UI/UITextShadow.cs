using TMPro;
using UnityEngine;

namespace ProjectVita.UI
{
    /// <summary>
    /// 굵은 글자의 딱딱한 그림자 (무드 시안의 text-shadow: 10px 10px 0). 그림자는 원본 앞(아래)에 놓인 다른 TMP이고,
    /// 원본 글자가 바뀌면(해독 효과 등) 따라 바꾼다. 그림자의 위치와 색은 씬에서 그림자 오브젝트를 고친다.
    /// </summary>
    public sealed class UITextShadow : MonoBehaviour
    {
        [SerializeField] TMP_Text source;
        [SerializeField] TMP_Text shadow;

        void LateUpdate()
        {
            if (source == null || shadow == null) return;
            if (shadow.text != source.text) shadow.text = source.text;
            if (shadow.maxVisibleCharacters != source.maxVisibleCharacters) shadow.maxVisibleCharacters = source.maxVisibleCharacters;
            if (!Mathf.Approximately(shadow.characterSpacing, source.characterSpacing)) shadow.characterSpacing = source.characterSpacing;
            shadow.alpha = source.alpha;
        }
    }
}
