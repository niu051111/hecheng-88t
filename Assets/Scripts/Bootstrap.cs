using UnityEngine;
using UnityEngine.UI;

namespace HeChengDaFeiYu
{
    /// <summary>
    /// Put this single component on an empty GameObject in an empty scene and press Play.
    /// Builds camera, tank, danger line and UI at runtime; replace with art/prefabs later.
    /// </summary>
    public sealed class Bootstrap : MonoBehaviour
    {
        private void Awake()
        {
            Physics2D.gravity = new Vector2(0f, -9.8f);
            BuildCamera();
            BuildTank();
            var manager = gameObject.AddComponent<GameManager>();
            BuildUi(manager);
        }

        private void BuildCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                cam = go.AddComponent<Camera>();
            }
            cam.orthographic = true;
            cam.orthographicSize = 5.2f;
            cam.transform.position = new Vector3(0f, 0.2f, -10f);
            cam.backgroundColor = new Color(0.04f, 0.16f, 0.32f);
        }

        private void BuildTank()
        {
            // Water backdrop
            Quad("Water", new Vector2(0f, -0.4f), new Vector2(5.4f, 7.6f),
                new Color(0.08f, 0.35f, 0.62f, 0.85f), -2);
            // Floor + walls
            Wall("Floor", new Vector2(0f, GameManager.FloorY - 0.25f), new Vector2(5.6f, 0.5f));
            Wall("LeftWall", new Vector2(-GameManager.TankHalfWidth - 0.25f, 0f), new Vector2(0.5f, 9f));
            Wall("RightWall", new Vector2(GameManager.TankHalfWidth + 0.25f, 0f), new Vector2(0.5f, 9f));
            // Danger line
            Quad("DangerLine", new Vector2(0f, GameManager.DangerY),
                new Vector2(GameManager.TankHalfWidth * 2f, 0.05f),
                new Color(1f, 0.25f, 0.25f, 0.9f), 1);
        }

        private void Wall(string name, Vector2 pos, Vector2 size)
        {
            var go = Quad(name, pos, size, new Color(0.10f, 0.25f, 0.45f), 0);
            var col = go.AddComponent<BoxCollider2D>();
            col.size = Vector2.one;
            col.sharedMaterial = new PhysicsMaterial2D(name) { friction = 0.05f, bounciness = 0.1f };
        }

        private GameObject Quad(string name, Vector2 pos, Vector2 size, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.position = pos;
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            var tex = new Texture2D(4, 4);
            for (int i = 0; i < 16; i++) tex.SetPixel(i % 4, i / 4, Color.white);
            tex.Apply();
            sr.sprite = Sprite.Create(tex, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
            sr.color = color;
            sr.sortingOrder = order;
            return go;
        }

        private void BuildUi(GameManager manager)
        {
            var canvasGo = new GameObject("Canvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(750f, 1334f);
            canvasGo.AddComponent<GraphicRaycaster>();
            if (FindObjectOfType<UnityEngine.EventSystems.EventSystem>() == null)
            {
                var es = new GameObject("EventSystem");
                es.AddComponent<UnityEngine.EventSystems.EventSystem>();
                es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            }

            manager.ScoreText = MakeText(canvasGo.transform, "Score", new Vector2(0f, 600f), 40);
            manager.NextText = MakeText(canvasGo.transform, "Next", new Vector2(0f, 545f), 32);
            manager.HintText = MakeText(canvasGo.transform, "Hint", new Vector2(0f, -500f), 30);

            MakeButton(canvasGo.transform, "捞鱼网", new Vector2(-270f, -590f), manager.ArmNet);
            MakeButton(canvasGo.transform, "搅一搅", new Vector2(-90f, -590f), manager.UseStir);
            MakeButton(canvasGo.transform, "进化药水", new Vector2(90f, -590f), manager.ArmPotion);
            MakeButton(canvasGo.transform, "重开", new Vector2(270f, -590f), manager.Restart);

            var ult = MakeButton(canvasGo.transform, "大招", new Vector2(0f, -430f), manager.OnUltimateButton);
            manager.UltimateButton = ult;
            manager.UltimateText = ult.GetComponentInChildren<Text>();
            var rt = ult.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(420f, 72f);
            ult.GetComponent<Image>().color = new Color(0.95f, 0.70f, 0.15f);
        }

        private Text MakeText(Transform parent, string name, Vector2 pos, int size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var text = go.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = size;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(720f, 70f);
            return text;
        }

        private Button MakeButton(Transform parent, string label, Vector2 pos,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button_" + label);
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.15f, 0.40f, 0.70f, 0.95f);
            var button = go.AddComponent<Button>();
            button.onClick.AddListener(onClick);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(160f, 64f);

            var textGo = new GameObject("Text");
            textGo.transform.SetParent(go.transform, false);
            var text = textGo.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = label;
            text.fontSize = 30;
            text.alignment = TextAnchor.MiddleCenter;
            text.color = Color.white;
            var trt = textGo.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero; trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero; trt.offsetMax = Vector2.zero;
            return button;
        }
    }
}
