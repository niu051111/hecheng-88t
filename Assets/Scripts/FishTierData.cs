using UnityEngine;

namespace HeChengDaFeiYu
{
    public enum SkillKind
    {
        DashEscape, BubbleShield, InflateRam, EggSpawn, LeapSlam, BirthBaby,
        SonarField, FrenzyCharge, WaveField, KrillField, TideField
    }

    [System.Serializable]
    public sealed class FishTierData
    {
        public int Tier;
        public string Name;
        public string WeightLabel;
        public float Radius;
        public int MaxHp;
        public int Score;
        public Color Color;
        public string SkillName;
        public SkillKind Skill;
        public float SkillCooldown;

        public FishTierData(int tier, string name, string weight, float radius, int hp,
            int score, Color color, string skillName, SkillKind skill, float cooldown)
        {
            Tier = tier; Name = name; WeightLabel = weight; Radius = radius;
            MaxHp = hp; Score = score; Color = color;
            SkillName = skillName; Skill = skill; SkillCooldown = cooldown;
        }
    }

    public static class FishTiers
    {
        public const int MaxTier = 10;

        // Display weight is for传播/预期；physics mass is compressed in Fish.ApplyTier.
        public static readonly FishTierData[] All =
        {
            new FishTierData(0,"小鱼苗","5克",0.28f,6,1,new Color(0.55f,0.85f,1f),"惊群窜逃",SkillKind.DashEscape,7f),
            new FishTierData(1,"小胖丁","30克",0.36f,12,3,new Color(1f,0.75f,0.85f),"泡泡护盾",SkillKind.BubbleShield,12f),
            new FishTierData(2,"圆滚鱼","125克",0.46f,20,6,new Color(1f,0.85f,0.45f),"鼓气冲撞",SkillKind.InflateRam,11f),
            new FishTierData(3,"鼓鼓鲫","650克",0.58f,32,12,new Color(0.65f,0.95f,0.65f),"产卵孵化",SkillKind.EggSpawn,18f),
            new FishTierData(4,"贪吃鲤","2.8千克",0.72f,48,25,new Color(1f,0.55f,0.40f),"跃龙门",SkillKind.LeapSlam,14f),
            new FishTierData(5,"大肚鱼","12千克",0.88f,70,50,new Color(0.75f,0.65f,1f),"胎生宝宝",SkillKind.BirthBaby,20f),
            new FishTierData(6,"圆桶鱼","95千克",1.05f,100,100,new Color(0.45f,0.80f,0.95f),"声呐力场",SkillKind.SonarField,16f),
            new FishTierData(7,"肥鱼王","480千克",1.22f,140,200,new Color(1f,0.65f,0.25f),"血腥冲锋",SkillKind.FrenzyCharge,15f),
            new FishTierData(8,"深海胖霸","2.8吨",1.38f,190,400,new Color(0.35f,0.55f,0.95f),"造浪水流",SkillKind.WaveField,18f),
            new FishTierData(9,"巨无霸","16吨",1.52f,250,800,new Color(0.25f,0.40f,0.85f),"磷虾云",SkillKind.KrillField,20f),
            new FishTierData(10,"终极大肥鱼","88吨",1.68f,340,2000,new Color(1f,0.85f,0.25f),"镇塘潮汐",SkillKind.TideField,22f),
        };

        public static FishTierData Get(int tier) => All[Mathf.Clamp(tier, 0, MaxTier)];
    }
}
