using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HeChengDaFeiYu
{
    /// <summary>
    /// Core loop: aim/drop -> merge -> food chain / siege / skills -> ultimate.
    /// Tank coordinates: x in [-2.5, 2.5], floor y=-3.6, danger line y=2.55.
    /// </summary>
    public sealed class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        public const float TankHalfWidth = 2.5f;
        public const float FloorY = -3.6f;
        public const float DangerY = 2.55f;
        public const float DropY = 3.25f;

        private readonly List<Fish> fishes = new List<Fish>();
        private Fish preview;
        private int currentTier;
        private int nextTier;
        private int dropCount;
        private float dropReadyAt;
        private float dangerSince = -1f;
        private int chain;
        private float chainUntil;
        private bool gameOver;
        private bool ultimateUnlocked;
        private int ultimateCharges;
        private int ultimateUsed;
        private float siegeImmuneAllUntil;
        private float sonarSlowUntil;
        private int propNet = 2, propStir = 1, propPotion = 1;
        private int armedProp; // 0 none, 1 net, 2 potion
        private IRewardedAdProvider ad;

        public int Score { get; private set; }
        public int HighScore { get; private set; }
        public IReadOnlyList<Fish> Fishes => fishes;

        // UI (built by Bootstrap, assigned here)
        public Text ScoreText, NextText, HintText, UltimateText;
        public Button UltimateButton;

        private static readonly int[] FirstDrops = { 0, 0, 1, 0, 1, 2 };

        private void Awake()
        {
            Instance = this;
            ad = new SimulatedRewardedAd(this);
            HighScore = PlayerPrefs.GetInt("hecheng_high", 0);
        }

        private void Start()
        {
            currentTier = RollTier();
            nextTier = RollTier();
            SpawnPreview();
            RefreshUi("移动瞄准，松手投放。两条同级合成更大的鱼！");
        }

        // ---------- spawning / dropping ----------
        private int RollTier()
        {
            if (dropCount < FirstDrops.Length) return FirstDrops[dropCount];
            float r = Random.value;
            int max = Score > 400 ? 4 : Score > 120 ? 3 : 2;
            int tier = r < 0.45f ? 0 : r < 0.75f ? 1 : r < 0.92f ? 2 : 3;
            return Mathf.Min(tier, max);
        }

        public Fish SpawnFish(int tier, Vector2 pos, float hpRatio = 1f)
        {
            var go = new GameObject("Fish_" + FishTiers.Get(tier).Name);
            go.transform.position = pos;
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<CircleCollider2D>();
            var fish = go.AddComponent<Fish>();
            fish.Init(tier, hpRatio);
            fishes.Add(fish);
            if (tier >= 6) ultimateUnlocked = true;
            return fish;
        }

        private void SpawnPreview()
        {
            if (preview != null) Destroy(preview.gameObject);
            preview = SpawnFish(currentTier, new Vector2(0f, DropY));
            fishes.Remove(preview);
            preview.SetPreview(true);
        }

        private void Update()
        {
            if (gameOver) return;
            HandleInput();
            CheckDangerLine();
            TickFoodChain();
            TickSiege();
            TickSkills();
            fishes.RemoveAll(f => f == null);
        }

        private void HandleInput()
        {
            Vector2 pointer;
            bool pressed, released;
            if (Input.touchCount > 0)
            {
                var t = Input.GetTouch(0);
                pointer = t.position;
                pressed = t.phase == TouchPhase.Began;
                released = t.phase == TouchPhase.Ended;
            }
            else
            {
                pointer = Input.mousePosition;
                pressed = Input.GetMouseButtonDown(0);
                released = Input.GetMouseButtonUp(0);
            }

            // Ignore taps on the UI strip at the bottom of the screen.
            if (pointer.y < Screen.height * 0.16f) return;

            Vector3 world = Camera.main.ScreenToWorldPoint(pointer);
            if (preview != null)
            {
                float r = FishTiers.Get(currentTier).Radius;
                float x = Mathf.Clamp(world.x, -TankHalfWidth + r, TankHalfWidth - r);
                preview.transform.position = new Vector3(x, DropY, 0f);
            }

            if (pressed && armedProp != 0)
            {
                UseArmedProp(world);
                return;
            }
            if (released && Time.time >= dropReadyAt) Drop();
        }

        private void Drop()
        {
            if (preview == null) return;
            float x = preview.transform.position.x;
            Destroy(preview.gameObject);
            preview = null;
            var fish = SpawnFish(currentTier, new Vector2(x, DropY));
            fish.Body.velocity = Vector2.down * 0.5f;
            dropCount++;
            dropReadyAt = Time.time + 0.20f; // 投放间隔 0.2 秒
            currentTier = nextTier;
            nextTier = RollTier();
            SpawnPreview();
            RefreshUi(null);
        }

        // ---------- merge ----------
        public void TryMerge(Fish a, Fish b)
        {
            if (gameOver || a == null || b == null || a == b) return;
            if (a.MergeLocked || b.MergeLocked || a.Tier != b.Tier) return;
            a.MergeLocked = b.MergeLocked = true; // atomic lock, no double merge

            Vector2 pos = (a.transform.position + b.transform.position) / 2f;
            float hpRatio = (a.HpRatio + b.HpRatio) / 2f; // 继承合成前百分比血量
            int newTier = a.Tier + 1;

            fishes.Remove(a); fishes.Remove(b);
            Destroy(a.gameObject); Destroy(b.gameObject);

            if (newTier > FishTiers.MaxTier)
            {
                AddScore(2000);
                RefreshUi("两条终极大肥鱼相遇，化作 2000 分！");
                return;
            }

            var merged = SpawnFish(newTier, pos, hpRatio);
            merged.Body.velocity = Vector2.up * 1.2f;
            chain = Time.time < chainUntil ? chain + 1 : 1;
            chainUntil = Time.time + 2.5f;
            int gained = merged.Data.Score * Mathf.Max(1, chain);
            AddScore(gained);
            GrantPropOnMerge(newTier);
            string chainName = chain >= 4 ? "超级大丰收" : chain == 3 ? "鱼塘暴动"
                : chain == 2 ? "疯狂长膘" : "";
            RefreshUi(chainName.Length > 0
                ? chainName + "！合出 " + merged.Data.Name + "（" + merged.Data.WeightLabel + "）"
                : "合出 " + merged.Data.Name + "（" + merged.Data.WeightLabel + "）");
            if (newTier == FishTiers.MaxTier)
                RefreshUi("🎉 合成终极大肥鱼！88 吨！");
        }

        private void GrantPropOnMerge(int tier)
        {
            if (tier == 3) propNet++;
            else if (tier == 6) propStir++;
            else if (tier == 8) propPotion++;
            else if (tier == 9) propNet++;
        }

        private void AddScore(int amount)
        {
            Score += amount;
            if (Score > HighScore)
            {
                HighScore = Score;
                PlayerPrefs.SetInt("hecheng_high", HighScore);
            }
        }

        // ---------- danger line / game over ----------
        private void CheckDangerLine()
        {
            bool over = false;
            foreach (var f in fishes)
            {
                if (f == null || Time.time - f.BornAt < 1.5f) continue;
                if (f.transform.position.y + f.Data.Radius > DangerY &&
                    Mathf.Abs(f.Body.velocity.y) < 0.6f) { over = true; break; }
            }
            if (!over) { dangerSince = -1f; return; }
            if (dangerSince < 0f) dangerSince = Time.time;
            float left = 2.5f - (Time.time - dangerSince);
            if (left <= 0f) GameOver();
            else RefreshUi("⚠ 鱼顶越线，" + left.ToString("0.0") + " 秒后失败——用道具或大招救场！");
        }

        private void GameOver()
        {
            gameOver = true;
            RefreshUi("鱼塘满了！得分 " + Score + "，最高 " + HighScore + "。点重开再来。");
        }

        public void Restart()
        {
            foreach (var f in fishes) if (f != null) Destroy(f.gameObject);
            fishes.Clear();
            Score = 0; dropCount = 0; chain = 0; gameOver = false;
            ultimateCharges = 0; ultimateUsed = 0; ultimateUnlocked = false;
            propNet = 2; propStir = 1; propPotion = 1;
            currentTier = RollTier(); nextTier = RollTier();
            SpawnPreview();
            RefreshUi("新的一局：合出 88 吨终极大肥鱼！");
        }

        // ---------- food chain ----------
        private float nextHuntScan;
        private void TickFoodChain()
        {
            if (Time.time < nextHuntScan) return;
            nextHuntScan = Time.time + 0.35f;
            foreach (var predator in fishes.ToArray())
            {
                if (predator == null || predator.Tier < 4) continue;
                if (Time.time < predator.HuntReadyAt) continue;
                Fish prey = FindPrey(predator);
                if (prey == null) continue;
                Hunt(predator, prey);
            }
        }

        private Fish FindPrey(Fish predator)
        {
            Fish best = null; float bestDist = 1.6f + predator.Tier * 0.12f;
            foreach (var f in fishes)
            {
                if (f == null || f == predator) continue;
                if (f.Tier > predator.Tier - 3) continue;              // 至少小 3 级
                if (predator.Tier < 9 && f.Tier >= 6) continue;        // 95千克以上一般吃不下
                float d = Vector2.Distance(predator.transform.position, f.transform.position);
                if (d < bestDist) { bestDist = d; best = f; }
            }
            return best;
        }

        private void Hunt(Fish predator, Fish prey)
        {
            int diff = predator.Tier - prey.Tier;
            float capture = Mathf.Clamp(0.42f + (diff - 3) * 0.13f, 0.42f, 0.95f);
            if (Time.time < sonarSlowUntil) capture -= 0.25f;
            // Prey flees and temporarily gains push power.
            Vector2 away = ((Vector2)prey.transform.position - (Vector2)predator.transform.position).normalized;
            prey.PushPowerUntil = Time.time + 1.2f;
            prey.Body.AddForce(away * 6f, ForceMode2D.Impulse);
            predator.Body.AddForce(-away * 2f, ForceMode2D.Impulse);

            float cooldown = Time.time < sonarSlowUntil ? 4.5f : 2.6f;
            predator.HuntReadyAt = Time.time + cooldown;

            if (Random.value > capture)
            {
                RefreshUi(prey.Data.Name + " 虎口逃生！");
                return;
            }
            float damage = 6f + diff * 5f;
            if (prey.TakeDamage(damage))
            {
                fishes.Remove(prey);
                Destroy(prey.gameObject);
                AddScore(prey.Data.Score);
                predator.AppetiteEaten++;
                int appetite = 3 + Mathf.Max(0, predator.Tier - 4); // 越大吃的越多
                if (predator.AppetiteEaten >= appetite && predator.Tier < 7)
                {
                    predator.AppetiteEaten = 0;
                    predator.SetTierKeepingRatio(predator.Tier + 1);
                    RefreshUi(predator.Data.Name + " 吃饱进化了！");
                }
                else RefreshUi(predator.Data.Name + " 吃掉了 " + prey.Data.Name);
            }
            else RefreshUi(prey.Data.Name + " 被咬伤逃走了");
            RefreshUi(null);
        }

        // ---------- siege: small fish gang up on big fish ----------
        private float nextSiegeScan;
        private void TickSiege()
        {
            if (Time.time < nextSiegeScan || Time.time < siegeImmuneAllUntil) return;
            nextSiegeScan = Time.time + 1.15f;
            foreach (var big in fishes.ToArray())
            {
                if (big == null || big.Tier < 7 || big.Tier >= FishTiers.MaxTier) continue;
                if (Time.time < big.SiegeImmuneUntil) continue;
                var attackers = new List<Fish>();
                foreach (var f in fishes)
                {
                    if (f == null || f == big || f.Tier > big.Tier - 3) continue;
                    if (Vector2.Distance(big.transform.position, f.transform.position) < big.Data.Radius + 1.1f)
                        attackers.Add(f);
                }
                if (attackers.Count < 3) continue;
                float dmg = attackers.Count * (1.1f + big.Tier * 0.15f);
                foreach (var a in attackers)
                    a.Body.AddForce(((Vector2)big.transform.position - (Vector2)a.transform.position).normalized * 1.5f,
                        ForceMode2D.Impulse);
                if (big.TakeDamage(dmg))
                {
                    big.SetTierKeepingRatio(big.Tier - 1);
                    big.Heal(big.Data.MaxHp * 0.5f);
                    big.SiegeImmuneUntil = Time.time + 9f;
                    RefreshUi("小鱼围攻 ×" + attackers.Count + "！" + big.Data.Name + " 被啃瘦降级了");
                }
                else RefreshUi("小鱼围攻 " + big.Data.Name + " ×" + attackers.Count + "，先清鱼群！");
            }
        }

        // ---------- skills (all automatic) ----------
        private void TickSkills()
        {
            foreach (var fish in fishes.ToArray())
            {
                if (fish == null || Time.time < fish.SkillReadyAt) continue;
                fish.SkillReadyAt = Time.time + fish.Data.SkillCooldown;
                CastSkill(fish);
            }
        }

        private void CastSkill(Fish fish)
        {
            Vector2 pos = fish.transform.position;
            switch (fish.Data.Skill)
            {
                case SkillKind.DashEscape:
                    fish.PushPowerUntil = Time.time + 1f;
                    fish.Body.AddForce(new Vector2(Random.Range(-1f, 1f), 1f).normalized * 5f, ForceMode2D.Impulse);
                    break;
                case SkillKind.BubbleShield:
                    fish.AddShield(10f);
                    break;
                case SkillKind.InflateRam:
                    fish.Body.AddForce(Vector2.right * (pos.x < 0 ? 6f : -6f), ForceMode2D.Impulse);
                    break;
                case SkillKind.EggSpawn:
                    if (fishes.Count < 42)
                        for (int i = -1; i <= 1; i++)
                            SpawnFish(0, pos + new Vector2(i * 0.45f, -0.4f)).Body.velocity =
                                new Vector2(i * 1.2f, 0.5f);
                    break;
                case SkillKind.LeapSlam:
                    fish.Body.AddForce(Vector2.up * 9f, ForceMode2D.Impulse);
                    StartCoroutine(SlamAfter(fish, 0.65f));
                    break;
                case SkillKind.BirthBaby:
                    if (fishes.Count < 43) SpawnFish(0, pos + Vector2.down * 0.7f);
                    break;
                case SkillKind.SonarField:
                    sonarSlowUntil = Time.time + 6f;
                    break;
                case SkillKind.FrenzyCharge:
                    Fish prey = FindPrey(fish);
                    if (prey != null)
                        fish.Body.AddForce(((Vector2)prey.transform.position - pos).normalized * 8f,
                            ForceMode2D.Impulse);
                    break;
                case SkillKind.WaveField:
                    foreach (var f in fishes)
                        if (f != null && f != fish)
                            f.Body.AddForce(new Vector2(pos.x < f.transform.position.x ? 2f : -2f, 1f),
                                ForceMode2D.Impulse);
                    break;
                case SkillKind.KrillField:
                case SkillKind.TideField:
                    foreach (var f in fishes)
                        if (f != null) { f.Heal(f.Data.MaxHp * 0.15f); f.Body.AddForce(Vector2.up * 0.8f, ForceMode2D.Impulse); }
                    break;
            }
            RefreshUi(fish.Data.Name + " 释放「" + fish.Data.SkillName + "」");
        }

        private IEnumerator SlamAfter(Fish fish, float delay)
        {
            yield return new WaitForSeconds(delay);
            if (fish == null) yield break;
            fish.Body.AddForce(Vector2.down * 10f, ForceMode2D.Impulse);
            foreach (var f in fishes)
                if (f != null && f != fish &&
                    Vector2.Distance(fish.transform.position, f.transform.position) < 1.6f)
                    f.TakeDamage(4f);
        }

        // ---------- props ----------
        public void ArmNet() { armedProp = propNet > 0 ? 1 : 0; RefreshUi(armedProp == 1 ? "点一条鱼捞走（肥鱼王以上捞不动）" : "捞鱼网用完了"); }
        public void ArmPotion() { armedProp = propPotion > 0 ? 2 : 0; RefreshUi(armedProp == 2 ? "点一条鱼进化一级（最高肥鱼王）" : "进化药水用完了"); }

        public void UseStir()
        {
            if (propStir <= 0) { RefreshUi("搅一搅用完了"); return; }
            propStir--;
            foreach (var f in fishes)
                if (f != null)
                    f.Body.AddForce(new Vector2(Random.Range(-3f, 3f), Random.Range(2f, 6f) / f.Body.mass),
                        ForceMode2D.Impulse);
            RefreshUi("搅一搅！轻鱼飞起，重鱼稳住");
        }

        private void UseArmedProp(Vector3 world)
        {
            Fish target = null; float best = 1.2f;
            foreach (var f in fishes)
            {
                if (f == null) continue;
                float d = Vector2.Distance(world, f.transform.position);
                if (d < best + f.Data.Radius) { best = d; target = f; }
            }
            if (target == null) return;
            if (armedProp == 1)
            {
                if (target.Tier >= 7) { RefreshUi("太肥了，捞不动！"); return; }
                propNet--; fishes.Remove(target); Destroy(target.gameObject);
                RefreshUi("捞走 " + target.Data.Name);
            }
            else if (armedProp == 2)
            {
                if (target.Tier >= 7) { RefreshUi("药水最高进化到肥鱼王"); return; }
                propPotion--;
                target.SetTierKeepingRatio(target.Tier + 1);
                RefreshUi("进化成 " + target.Data.Name + "（不计分）");
            }
            armedProp = 0;
            RefreshUi(null);
        }

        // ---------- ultimate: 双生合璧 (rewarded ad) ----------
        public void OnUltimateButton()
        {
            if (!ultimateUnlocked) { RefreshUi("合出 95 千克圆桶鱼后开启大招"); return; }
            if (ultimateCharges > 0) { CastUltimate(); return; }
            if (ultimateUsed >= 2) { RefreshUi("本局大招已用完（最多 2 次）"); return; }
            ad.Show(() =>
            {
                ultimateCharges++;
                RefreshUi("大招充能完成，再点一次释放「双生合璧」");
            }, () => RefreshUi("广告未看完，没有充能"));
        }

        private void CastUltimate()
        {
            Fish biggest = null;
            foreach (var f in fishes)
                if (f != null && (biggest == null || f.Tier > biggest.Tier)) biggest = f;
            if (biggest == null) return;
            ultimateCharges--; ultimateUsed++;
            var twin = SpawnFish(biggest.Tier,
                (Vector2)biggest.transform.position + Vector2.right * 0.3f, biggest.HpRatio);
            foreach (var f in fishes) if (f != null) f.HealFull();
            siegeImmuneAllUntil = Time.time + 15f;
            TryMerge(biggest, twin); // 16吨巨无霸一发直达 88 吨
            RefreshUi("双生合璧！复制最大鱼强制合成，全塘回满血");
        }

        // ---------- UI ----------
        private void RefreshUi(string hint)
        {
            if (ScoreText != null) ScoreText.text = "分数 " + Score + "  最高 " + HighScore;
            if (NextText != null)
                NextText.text = "下一个 " + FishTiers.Get(nextTier).Name +
                    "  网×" + propNet + " 搅×" + propStir + " 药×" + propPotion;
            if (hint != null && HintText != null) HintText.text = hint;
            if (UltimateText != null)
                UltimateText.text = !ultimateUnlocked ? "大招未开启"
                    : ultimateCharges > 0 ? "释放双生合璧！"
                    : ultimateUsed >= 2 ? "大招已用完"
                    : "看广告充能双生合璧";
        }
    }
}
