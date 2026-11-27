using System;
using System.IO;
using System.Linq;
using System.Text;
using ProjectVita.Core;
using ProjectVita.Story;
using UnityEditor;
using UnityEngine;

namespace ProjectVita.EditorTools
{
    /// <summary>
    /// Data/Quest.csv가 바뀌면 Dialogue/_Generated/Progress.yarn을 다시 만든다 (퀘스트, 결속, 영입, 엔딩에 쓰는 Yarn 변수 선언).
    /// 수동: Tools > Project Vita > 진행 변수 선언 만들기.
    /// </summary>
    sealed class ProgressDeclGenerator : AssetPostprocessor
    {
        const string QuestCsv = "Assets/_Project/Data/Quest.csv";
        const string OutPath = "Assets/_Project/Dialogue/_Generated/Progress.yarn";

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Any(p => p == QuestCsv)) Generate();
        }

        [MenuItem("Tools/Project Vita/진행 변수 선언 만들기", priority = 15)]
        public static void Generate()
        {
            var asset = AssetDatabase.LoadAssetAtPath<TextAsset>(QuestCsv);
            if (asset == null) return;
            var sb = new StringBuilder();
            sb.Append("title: Generated_Progress\n---\n");
            sb.Append("// 자동 생성 파일이다. 고치지 않는다. (Data/Quest.csv에서 만든다)\n");
            sb.Append("// 퀘스트: 0 = 시작 전, 1 = 진행 중, 2 = 완료. 대사에서는 <<quest start id>>, <<quest done id>>로 바꾼다.\n");
            foreach (var row in CsvTable.Parse("Quest", asset.text).Rows)
            {
                string id = row["quest_id"];
                if (!string.IsNullOrEmpty(id)) sb.Append($"<<declare $quest_{id} = 0>>\n");
            }
            sb.Append("// 결속 (0~100). <<bond 캐릭터 5>>\n");
            foreach (string id in GameProgress.BondCharacters) sb.Append($"<<declare $bond_{id} = 0>>\n");
            sb.Append("// 서브 캐릭터 영입. <<recruit id>>\n");
            foreach (string id in GameProgress.SubCharacters) sb.Append($"<<declare $recruit_{id} = false>>\n");
            sb.Append("// 엔딩 판정에 쓰는 값. 진 최종보스전이 끝난 뒤 대사에서 넣는다 (예: <<set $final_boss_hp_percent = $last_battle_hp_percent>>)\n");
            sb.Append("<<declare $last_battle_hp_percent = 0>>\n<<declare $final_boss_hp_percent = 0>>\n<<declare $final_boss_wipe = false>>\n===\n");

            string text = sb.ToString();
            Directory.CreateDirectory(Path.GetDirectoryName(OutPath));
            if (File.Exists(OutPath) && File.ReadAllText(OutPath) == text) return;
            File.WriteAllText(OutPath, text, new UTF8Encoding(false));
            AssetDatabase.ImportAsset(OutPath);
            Debug.Log("[진행] Dialogue/_Generated/Progress.yarn을 만들었다.");
        }
    }
}
