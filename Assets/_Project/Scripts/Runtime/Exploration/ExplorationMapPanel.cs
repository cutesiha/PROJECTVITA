using System;
using System.Collections.Generic;
using ProjectVita.UI;
using UnityEngine;
using UnityEngine.UI;

namespace ProjectVita.Exploration
{
    /// <summary>
    /// 지도 창 (임시 UI 시안 explore-b-click.html의 MAP). 장소 화면 위에 창으로 뜬다.
    /// - 노드: Nodes 안에 미리 놓은 ExplorationMapNode를 locationId로 찾는다. 없으면 NodeTemplate을 복제해 자동 배치한다.
    /// - 선: 지금 장소에서 갈 수 있는 장소마다 점선. 마우스를 올린 장소의 선은 시안으로 바뀐다.
    /// - 조건(unlock_if)을 채우지 못한 장소는 보이지 않는다.
    /// 오브젝트를 처음부터 꺼 둬도 동작한다 (Show가 켠다).
    /// </summary>
    public sealed class ExplorationMapPanel : MonoBehaviour
    {
        [SerializeField] UIPanelAnim panel;
        [SerializeField] RectTransform nodeRoot;
        [SerializeField] ExplorationMapNode nodeTemplate;
        [SerializeField] RectTransform lineRoot;
        [SerializeField] RawImage lineTemplate;
        [SerializeField] Button closeButton;

        [Header("선")]
        [SerializeField] Color lineColor = new Color(0.48f, 0.51f, 0.65f, 0.26f);
        [SerializeField] Color lineActiveColor = new Color(0.30f, 0.72f, 1f, 0.55f);
        [Tooltip("점선 한 마디(선 + 빈칸)의 길이 (px)")]
        [SerializeField] float dashPeriod = 18f;
        [Tooltip("선이 육각형 안으로 들어가지 않게 양 끝에서 비우는 길이 (px)")]
        [SerializeField] float lineGap = 46f;

        [Header("자동 배치 (노드를 놓지 않은 장소)")]
        [SerializeField] Vector2 autoStart = new Vector2(-380f, 60f);
        [SerializeField] Vector2 autoStep = new Vector2(190f, -120f);

        public bool IsShown => panel != null && panel.IsShown;

        /// <summary>닫기 버튼을 눌렀을 때.</summary>
        public event Action CloseRequested;

        readonly List<ExplorationMapNode> placed = new List<ExplorationMapNode>();
        readonly List<ExplorationMapNode> spawned = new List<ExplorationMapNode>();
        readonly List<(ExplorationMapNode node, RawImage line)> lines = new List<(ExplorationMapNode, RawImage)>();
        bool initialized;

        void Awake()
        {
            if (initialized) return;
            Init();
            panel.HideInstant();
        }

        void Init()
        {
            if (initialized) return;
            initialized = true;
            if (nodeTemplate != null) nodeTemplate.gameObject.SetActive(false);
            if (lineTemplate != null) lineTemplate.gameObject.SetActive(false);
            foreach (var n in nodeRoot.GetComponentsInChildren<ExplorationMapNode>(true))
                if (n != nodeTemplate) placed.Add(n);
            if (closeButton != null) closeButton.onClick.AddListener(() => CloseRequested?.Invoke());
        }

        public void Show(IReadOnlyList<ExplorationData.LocationDef> visible, string currentId, Func<string, bool> isVisited,
            Action<string> pick, bool closable)
        {
            Init();
            foreach (var n in placed) n.gameObject.SetActive(false);
            foreach (var n in spawned) Destroy(n.gameObject);
            spawned.Clear();
            foreach (var l in lines) Destroy(l.line.gameObject);
            lines.Clear();

            ExplorationMapNode current = null;
            var shown = new List<ExplorationMapNode>();
            int auto = 0;
            foreach (var loc in visible)
            {
                var node = FindPlaced(loc.id);
                if (node == null)
                {
                    if (nodeTemplate == null) continue;
                    node = Instantiate(nodeTemplate, nodeRoot);
                    var rt = (RectTransform)node.transform;
                    rt.anchoredPosition = autoStart + new Vector2(autoStep.x * auto, auto % 2 == 0 ? 0f : autoStep.y);
                    auto++;
                    spawned.Add(node);
                    if (Debug.isDebugBuild) Debug.Log($"[탐색] 지도에 장소 '{loc.id}' 노드가 없어서 자동으로 놓았다. 씬의 지도 Nodes에 노드를 놓고 locationId를 적으면 그 자리에 나온다.");
                }
                node.gameObject.SetActive(true);
                bool isCurrent = string.Equals(loc.id, currentId, StringComparison.OrdinalIgnoreCase);
                node.Bind(loc, isCurrent, isVisited(loc.id), pick);
                if (isCurrent) current = node;
                shown.Add(node);
            }

            // 지금 장소에서 다른 장소로 점선
            if (current != null && lineTemplate != null)
            {
                foreach (var node in shown)
                {
                    if (node == current) continue;
                    var line = Instantiate(lineTemplate, lineRoot);
                    line.gameObject.SetActive(true);
                    Connect(line, ((RectTransform)current.transform).anchoredPosition, ((RectTransform)node.transform).anchoredPosition);
                    lines.Add((node, line));
                }
            }

            if (closeButton != null) closeButton.gameObject.SetActive(closable);
            panel.Show();
            UIPanelAnim.Stagger(nodeRoot, destroyCancellationToken, 0.1f, 0.06f, 0.28f);
        }

        public void Hide()
        {
            if (panel != null) panel.Hide();
        }

        void Update()
        {
            foreach (var (node, line) in lines)
                if (node != null && line != null) line.color = node.IsHovered ? lineActiveColor : lineColor;
        }

        ExplorationMapNode FindPlaced(string id)
        {
            foreach (var n in placed)
                if (n != null && string.Equals(n.LocationId, id, StringComparison.OrdinalIgnoreCase)) return n;
            return null;
        }

        /// <summary>두 점 사이를 잇는 점선 (가운데 기준으로 돌린 RawImage, uvRect로 점선을 반복).</summary>
        void Connect(RawImage line, Vector2 a, Vector2 b)
        {
            var d = b - a;
            float length = Mathf.Max(0f, d.magnitude - lineGap * 2f);
            var rt = line.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (a + b) * 0.5f;
            rt.sizeDelta = new Vector2(length, rt.sizeDelta.y);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            line.uvRect = new Rect(0f, 0f, length / Mathf.Max(1f, dashPeriod), 1f);
            line.color = lineColor;
        }
    }
}
