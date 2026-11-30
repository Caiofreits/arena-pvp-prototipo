using UnityEngine;
using UnityEngine.UI;

namespace Arena.Game
{
    /// <summary>
    /// Painel de amigos, por cima da tela atual (lado direito): lista com quem está online, convidar para o grupo e
    /// adicionar por código. Sem servidor, a lista é de exemplo e os convites só avisam que chegam depois.
    /// </summary>
    public sealed class FriendsPanel : MenuScreen
    {
        private static readonly string[] Names = { "Marina", "Kairo_77", "Lumen", "Tupã", "Brisa", "Okami" };
        private static readonly string[] Status = { "Online", "Em partida · 3x3", "Online", "Offline há 2 h", "No menu", "Offline há 1 dia" };

        public override bool Overlay => true;

        protected override void Build()
        {
            var shade = MenuKit.Hit(Root, () => M.Back(), "Fechar");
            ((Image)shade.targetGraphic).color = MenuKit.Alpha(Color.black, 0.45f);
            MenuKit.Stretch(shade, 0, 0, 0, 0);

            var panel = MenuKit.Box(Root, MenuKit.Panel, "Amigos");
            panel.raycastTarget = true;
            var rt = (RectTransform)panel.transform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.sizeDelta = new Vector2(440f, 0f);
            rt.anchoredPosition = Vector2.zero;

            var title = MenuKit.Label(panel.transform, "Amigos", 28, MenuKit.Ink, TextAnchor.MiddleLeft, FontStyle.Bold);
            MenuKit.Place(title, Anchor.TopLeft, 24, 18, 260, 44);
            var close = MenuKit.Button(panel.transform, "Fechar", ButtonKind.Normal, () => M.Back(), 18);
            MenuKit.Place(close, Anchor.TopRight, 20, 18, 110, 48);
            var note = MenuKit.Label(panel.transform, "Exemplo: amigos de verdade, convites e status chegam com o servidor.", 15, MenuKit.Gold, TextAnchor.UpperLeft);
            MenuKit.Place(note, Anchor.TopLeft, 24, 70, 392, 44);

            var scroll = MenuKit.Scroll(panel.transform, out var content, Vector2.zero, 8f, 2f);
            MenuKit.Stretch(scroll, 18, 120, 18, 100);
            for (int i = 0; i < Names.Length; i++)
            {
                bool online = Status[i] == "Online" || Status[i] == "No menu";
                var row = MenuKit.Row(content, 76, MenuKit.Panel2, Names[i]);
                var dot = MenuKit.Box(row.transform, online ? MenuKit.Green : Status[i].StartsWith("Em") ? MenuKit.Gold : MenuKit.Line, "Situação", MenuKit.Pill);
                MenuKit.Place(dot, Anchor.Left, 16, 0, 14, 14);
                var name = MenuKit.Label(row.transform, Names[i], 19, MenuKit.Ink, TextAnchor.LowerLeft, FontStyle.Bold);
                MenuKit.Stretch(name, 42, 8, 140, 38);
                var st = MenuKit.Label(row.transform, Status[i], 14, MenuKit.Muted, TextAnchor.UpperLeft);
                MenuKit.Stretch(st, 42, 40, 140, 6);
                if (!online) continue;
                string who = Names[i];
                var invite = MenuKit.Button(row.transform, "Convidar", ButtonKind.Primary, () => M.Toast("Convite para " + who + " chega com o servidor."), 17);
                MenuKit.Place(invite, Anchor.Right, 12, 0, 120, 50);
            }

            var add = MenuKit.Button(panel.transform, "Adicionar por código", ButtonKind.Normal, () => M.Toast("Código de amigo chega com o servidor."), 19);
            MenuKit.Place(add, Anchor.Bottom, 0, 24, 392, 62);
        }
    }
}
