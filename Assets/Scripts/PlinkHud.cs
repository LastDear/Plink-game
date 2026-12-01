using UnityEngine;

namespace Plink
{
    public sealed class PlinkHud : MonoBehaviour
    {
        [SerializeField] private PlinkGame game;
        [SerializeField] private Camera boardCamera;

        private static readonly Color Ink = new Color32(38, 48, 42, 255);
        private static readonly Color Muted = new Color32(83, 91, 83, 255);
        private static readonly Color Paper = new Color32(246, 244, 235, 255);
        private static readonly Color Felt = new Color32(228, 233, 220, 255);
        private static readonly Color Rule = new Color32(167, 174, 158, 255);
        private static readonly Color Green = new Color32(31, 87, 62, 255);
        private static readonly Color Highlight = new Color32(209, 224, 199, 255);
        private static readonly Color Red = new Color32(162, 68, 51, 255);
        private static readonly Rect Field = new(28, 79, 744, 595);

        private GUIStyle title, heading, body, secondary, cellIndex, cellCount, button, primaryButton;
        private float scale;
        private Vector2 offset;

        public void Configure(PlinkGame session, Camera camera)
        {
            game = session;
            boardCamera = camera;
        }

        private void Awake()
        {
            boardCamera.backgroundColor = Felt;
            boardCamera.orthographicSize = Mathf.Max(4.65f,
                (game.Board.Right - game.Board.Left + 0.9f) * Field.height / (2f * Field.width));
        }

        private void Update()
        {
            scale = Mathf.Min(Screen.width / 1080f, Screen.height / 702f);
            offset = (new Vector2(Screen.width, Screen.height) - new Vector2(1080, 702) * scale) * 0.5f;
            boardCamera.pixelRect = new Rect(offset.x + Field.x * scale,
                Screen.height - offset.y - Field.yMax * scale, Field.width * scale, Field.height * scale);
        }

        private void OnGUI()
        {
            if (scale <= 0f || game.Counts == null)
                return;

            if (title == null)
                InitializeStyles();

            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(scale, scale, 1));
            Fill(new Rect(0, 0, 1080, Field.y), Paper);
            Fill(new Rect(0, Field.y, Field.x, Field.height), Paper);
            Fill(new Rect(Field.xMax, Field.y, 1080 - Field.xMax, Field.height), Paper);
            Fill(new Rect(0, Field.yMax, 1080, 702 - Field.yMax), Paper);
            Fill(new Rect(28, 66, 1024, 1), Rule);
            Fill(Field, Rule, true);

            GUI.Label(new Rect(27, 9, 260, 49), "Plink", title);
            if (Button(new Rect(924, 18, 128, 34), game.Muted ? "Включить звук" : "Выключить звук"))
                game.Muted = !game.Muted;

            DrawSpawn();
            DrawCells();
            DrawControls();
            GUI.matrix = previous;
        }

        private void DrawControls()
        {
            const float x = 803f;
            const float width = 249f;
            GUI.Label(new Rect(x, 100, width, 25), "Цель", secondary);
            string selection = game.Selected < 0 ? "Свободный бросок" : $"Ячейка {game.Selected + 1}";
            GUI.Label(new Rect(x, 127, width, 35), selection, heading);

            if (game.Selected >= 0 && Button(new Rect(x, 171, width, 32), "Снять выбор"))
                game.Selected = -1;

            if (Button(new Rect(x, 229, width, 44), "Бросить шарик", true))
                game.Drop();
            if (Button(new Rect(x, 283, width, 38), game.Automatic ? "Остановить авто" : "Авто · 5 шариков/с"))
                game.SetAutomatic(!game.Automatic);

            Fill(new Rect(x, 347, width, 1), Rule);
            DrawStatistic(370, "В ячейках", game.Total.ToString());
            DrawStatistic(401, "В полёте", game.Active.ToString());
            if (game.Targeted > 0)
                DrawStatistic(432, "Попадания в цель", $"{game.Targeted - game.Misses}/{game.Targeted}");
            if (game.Error != null)
                GUI.Label(new Rect(x, 473, width, 35), game.Error, secondary);

            if (Button(new Rect(x, 636, width, 38), "Сбросить счёт"))
                game.Clear();
        }

        private void DrawStatistic(float y, string name, string value)
        {
            GUI.Label(new Rect(803, y, 184, 28), name, body);
            GUI.Label(new Rect(988, y, 64, 28), value, cellCount);
        }

        private void DrawSpawn()
        {
            Vector2 point = ScreenPosition(game.Board.SpawnPoint);
            Fill(new Rect(point.x - 16f, point.y - 7f, 4f, 14f), Red);
            Fill(new Rect(point.x + 12f, point.y - 7f, 4f, 14f), Red);
        }

        private void DrawCells()
        {
            float width = game.Board.CellWidth * Field.height / (2f * boardCamera.orthographicSize);
            for (int cell = 0; cell < game.Counts.Length; cell++)
            {
                Vector2 point = ScreenPosition(game.Board.CellPosition(cell));
                float x = point.x - width * 0.5f;
                Rect slot = new(x, point.y, width, Field.yMax - point.y - 1f);
                bool selected = cell == game.Selected;
                bool hot = slot.Contains(Event.current.mousePosition);
                Fill(slot, selected || hot ? Highlight : Paper);
                Fill(new Rect(x, slot.y, 1f, slot.height), Rule);
                Fill(new Rect(x, slot.y, width, selected || cell == game.LastCell ? 3f : 1f),
                    selected ? Green : cell == game.LastCell ? Red : Rule);

                if (GUI.Button(slot, GUIContent.none, GUIStyle.none))
                    game.Selected = selected ? -1 : cell;
                GUI.Label(new Rect(x, slot.y + 8, width, 22), (cell + 1).ToString(), cellIndex);
                GUI.Label(new Rect(x, slot.y + 30, width, 34), game.Counts[cell].ToString(), cellCount);
                if (cell == game.Counts.Length - 1)
                    Fill(new Rect(slot.xMax, slot.y, 1f, slot.height), Rule);
            }
        }

        private Vector2 ScreenPosition(Vector3 world)
        {
            Vector3 pixel = boardCamera.WorldToScreenPoint(world);
            return new Vector2((pixel.x - offset.x) / scale, (Screen.height - pixel.y - offset.y) / scale);
        }

        private bool Button(Rect rect, string text, bool primary = false)
        {
            bool hot = rect.Contains(Event.current.mousePosition);
            Fill(rect, primary ? (hot ? Ink : Green) : (hot ? Highlight : Paper));
            if (!primary)
                Fill(rect, Rule, true);
            return GUI.Button(rect, text, primary ? primaryButton : button);
        }

        private static void Fill(Rect rect, Color color, bool outline = false)
        {
            if (Event.current.type == EventType.Repaint)
                GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true,
                    0, color, outline ? 1 : 0, 0);
        }

        private void InitializeStyles()
        {
            title = Style(36, Ink, FontStyle.Bold);
            heading = Style(22, Ink, FontStyle.Bold);
            heading.wordWrap = false;
            body = Style(17, Ink);
            secondary = Style(15, Muted);
            cellIndex = Style(15, Muted, alignment: TextAnchor.MiddleCenter);
            cellCount = Style(21, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            button = Style(15, Ink, FontStyle.Bold, TextAnchor.MiddleCenter);
            primaryButton = Style(17, Paper, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        private static GUIStyle Style(int size, Color color, FontStyle weight = FontStyle.Normal,
            TextAnchor alignment = TextAnchor.MiddleLeft)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = size,
                fontStyle = weight,
                alignment = alignment,
                padding = new RectOffset(0, 0, 0, 0)
            };
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            return style;
        }
    }
}
