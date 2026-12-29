using UnityEngine;

namespace HeChengDaFeiYu
{
    [RequireComponent(typeof(Rigidbody2D), typeof(CircleCollider2D))]
    public sealed class Fish : MonoBehaviour
    {
        public int Tier { get; private set; }
        public float Hp { get; private set; }
        public float Shield { get; private set; }
        public bool MergeLocked { get; set; }
        public bool IsPreview { get; set; }
        public float BornAt { get; private set; }
        public float SkillReadyAt { get; set; }
        public float HuntReadyAt { get; set; }
        public float SiegeImmuneUntil { get; set; }
        public float PushPowerUntil { get; set; }
        public int AppetiteEaten { get; set; }
        public FishTierData Data => FishTiers.Get(Tier);
        public float HpRatio => Mathf.Clamp01(Hp / Data.MaxHp);
        public bool Alive => Hp > 0f;

        public Rigidbody2D Body { get; private set; }
        private CircleCollider2D circle;
        private SpriteRenderer bodyRenderer;
        private SpriteRenderer hpBack;
        private SpriteRenderer hpFill;
        private TextMesh label;
        private Vector3 squash = Vector3.one;
        private Vector3 squashVelocity;
        private static Sprite circleSprite;
        private static Sprite squareSprite;

        private void Awake()
        {
            Body = GetComponent<Rigidbody2D>();
            circle = GetComponent<CircleCollider2D>();
            EnsureSprites();

            var visualGo = new GameObject("Visual");
            visualGo.transform.SetParent(transform, false);
            bodyRenderer = visualGo.AddComponent<SpriteRenderer>();
            bodyRenderer.sprite = circleSprite;
            bodyRenderer.sortingOrder = 2;

            var labelGo = new GameObject("Label");
            labelGo.transform.SetParent(transform, false);
            label = labelGo.AddComponent<TextMesh>();
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontSize = 48;
            label.color = new Color(0.05f, 0.12f, 0.25f);
            labelGo.GetComponent<MeshRenderer>().sortingOrder = 4;

            hpBack = MakeBar("HpBack", new Color(0f, 0f, 0f, 0.45f), 5);
            hpFill = MakeBar("HpFill", new Color(0.25f, 0.95f, 0.55f), 6);
        }

        private SpriteRenderer MakeBar(string name, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = squareSprite;
            sr.color = color;
            sr.sortingOrder = order;
            return sr;
        }

        private static void EnsureSprites()
        {
            if (circleSprite != null) return;
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - size / 2f) / (size / 2f);
                float dy = (y - size / 2f) / (size / 2f);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((1f - d) * 24f);
                // Belly highlight: cheap but readable shading without art assets.
                float shade = 0.82f + 0.28f * Mathf.Clamp01(0.5f - dy * 0.5f);
                tex.SetPixel(x, y, new Color(shade, shade, shade, a));
            }
            tex.Apply();
            circleSprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);

            var white = new Texture2D(4, 4);
            for (int i = 0; i < 16; i++) white.SetPixel(i % 4, i / 4, Color.white);
            white.Apply();
            squareSprite = Sprite.Create(white, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f), 4);
        }

        public void Init(int tier, float hpRatio = 1f)
        {
            Tier = Mathf.Clamp(tier, 0, FishTiers.MaxTier);
            BornAt = Time.time;
            MergeLocked = false;
            Shield = 0f;
            AppetiteEaten = 0;
            SkillReadyAt = Time.time + Data.SkillCooldown;
            HuntReadyAt = Time.time + 2f;
            Hp = Mathf.Max(1f, Data.MaxHp * Mathf.Clamp01(hpRatio));
            ApplyTierVisuals();
        }

        public void SetTierKeepingRatio(int tier)
        {
            float ratio = HpRatio;
            Tier = Mathf.Clamp(tier, 0, FishTiers.MaxTier);
            Hp = Mathf.Max(1f, Data.MaxHp * ratio);
            ApplyTierVisuals();
        }

        private void ApplyTierVisuals()
        {
            float d = Data.Radius * 2f;
            transform.localScale = Vector3.one;
            circle.radius = Data.Radius;
            bodyRenderer.color = Data.Color;
            bodyRenderer.transform.localScale = new Vector3(d * 1.08f, d * 0.94f, 1f); // 胖肚皮

            // Physics mass is compressed (1 -> ~5.3x), display weight is not real mass.
            Body.mass = 1f + Tier * 0.43f;
            Body.gravityScale = 1f;
            Body.drag = 0.55f;
            Body.angularDrag = 2.5f;
            Body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            circle.sharedMaterial = new PhysicsMaterial2D("Fish")
            {
                friction = 0.05f,       // 不粘
                bounciness = 0.12f
            };

            label.text = Data.Name + "\n" + Data.WeightLabel;
            label.characterSize = Data.Radius * 0.16f;
            RefreshHpBar();
        }

        public void SetPreview(bool preview)
        {
            IsPreview = preview;
            Body.simulated = !preview;
            circle.enabled = !preview;
            hpBack.gameObject.SetActive(false);
            hpFill.gameObject.SetActive(false);
        }

        public void AddShield(float amount) => Shield += amount;
        public void Heal(float amount) { Hp = Mathf.Min(Data.MaxHp, Hp + amount); RefreshHpBar(); }
        public void HealFull() { Hp = Data.MaxHp; RefreshHpBar(); }

        /// <returns>true if this damage killed the fish.</returns>
        public bool TakeDamage(float amount)
        {
            if (Shield > 0f)
            {
                float absorbed = Mathf.Min(Shield, amount);
                Shield -= absorbed;
                amount -= absorbed;
            }
            Hp -= amount;
            RefreshHpBar();
            return Hp <= 0f;
        }

        private void RefreshHpBar()
        {
            bool show = !IsPreview && HpRatio < 0.999f;
            hpBack.gameObject.SetActive(show);
            hpFill.gameObject.SetActive(show);
            if (!show) return;
            float w = Data.Radius * 1.5f;
            float y = Data.Radius + 0.14f;
            hpBack.transform.localPosition = new Vector3(0f, y, 0f);
            hpBack.transform.localScale = new Vector3(w, 0.09f, 1f);
            hpFill.transform.localPosition = new Vector3(-w * (1f - HpRatio) / 2f, y, 0f);
            hpFill.transform.localScale = new Vector3(w * HpRatio, 0.07f, 1f);
            hpFill.color = Shield > 0f ? Color.cyan : new Color(0.25f, 0.95f, 0.55f);
        }

        private void Update()
        {
            // Soft body: spring back to a gentle breathing scale.
            float breathe = 1f + Mathf.Sin(Time.time * 2.2f + GetInstanceID()) * 0.015f;
            Vector3 target = new Vector3(breathe, 2f - breathe, 1f);
            squash = Vector3.SmoothDamp(squash, target, ref squashVelocity, 0.12f);
            bodyRenderer.transform.localScale = new Vector3(
                Data.Radius * 2f * 1.08f * squash.x,
                Data.Radius * 2f * 0.94f * squash.y, 1f);
            label.transform.rotation = Quaternion.identity;
            hpBack.transform.rotation = Quaternion.identity;
            hpFill.transform.rotation = Quaternion.identity;
        }

        private void OnCollisionEnter2D(Collision2D collision)
        {
            float impact = collision.relativeVelocity.magnitude;
            if (impact > 1.2f)
            {
                float amount = Mathf.Clamp((impact - 1.2f) * 0.10f, 0.08f, 0.35f);
                squash = new Vector3(1f + amount, 1f - amount, 1f);
            }
            if (IsPreview || MergeLocked) return;
            var other = collision.gameObject.GetComponent<Fish>();
            if (other != null && !other.IsPreview && other.Tier == Tier)
                GameManager.Instance?.TryMerge(this, other);
        }
    }
}
