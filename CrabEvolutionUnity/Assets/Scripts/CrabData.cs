using System;
using System.Collections.Generic;
using System.Linq;

namespace CrabEvolution
{
    [Serializable]
    public sealed class EvolutionNode
    {
        public readonly string Id, Name, Branch, Description;
        public readonly string[] Requires;
        public readonly int Cost, Crab, Hp, Attack, Defense, Speed, Regeneration;
        public readonly bool Hidden;

        public EvolutionNode(string id, string name, string branch, string requires, int cost, int crab,
            int hp, int attack, int defense, int speed, int regeneration, string description, bool hidden = false)
        {
            Id = id; Name = name; Branch = branch; Description = description;
            Requires = string.IsNullOrEmpty(requires) ? new string[0] : requires.Split(',').Distinct().ToArray();
            Cost = cost; Crab = crab; Hp = hp; Attack = attack; Defense = defense;
            Speed = speed; Regeneration = regeneration; Hidden = hidden;
        }
    }

    public static class CrabData
    {
        // Ported from src/data/evolution.js. Duplicate a_shell prerequisite in the source is normalized.
        public static readonly EvolutionNode[] Nodes = {
            new EvolutionNode("base","软体幼体","none","",0,0,0,0,0,0,0,"无壳的潮生幼体；从此开始适应环境"),
            new EvolutionNode("m_tidefin","潮鳍","mollusk","base",2,0,0,0,0,2,0,"深水免受水压；水中游速提升；冲刺后潜游 0.7 秒。与礁钳互斥"),
            new EvolutionNode("a_reefclaw","礁钳","arthropod","base",2,1,0,3,1,0,0,"浅滩移速与攻击范围提升；钳击将水中猎物拖近。与潮鳍互斥"),
            new EvolutionNode("a_claw1","小螯","arthropod","base",2,1,0,2,0,0,0,"钳击伤害 +2"),
            new EvolutionNode("a_shell","硬壳","arthropod","base",2,1,5,0,3,0,0,"护甲 +3；冲刺后短暂护壳"),
            new EvolutionNode("a_side","侧行步","arthropod","a_shell",3,1,0,0,0,3,0,"移动速度 +3"),
            new EvolutionNode("a_eye","复眼","arthropod","base",2,1,0,0,0,0,0,"扩大拾取感知范围"),
            new EvolutionNode("a_claw2","巨螯","arthropod","a_claw1,a_side",4,2,0,8,0,0,0,"伤害 +8；击退并短暂打断敌人"),
            new EvolutionNode("a_armor","甲壳装甲","arthropod","a_shell",5,2,10,0,8,0,0,"护甲 +8，生命 +10"),
            new EvolutionNode("a_regen","再生螯","arthropod","a_claw2",5,1,0,0,0,0,3,"每秒恢复生命"),
            new EvolutionNode("a_king","帝王之钳","arthropod","a_claw2,a_armor",7,3,30,15,5,0,0,"高伤重甲，击退仍有效"),
            new EvolutionNode("a_coconut","椰子蟹爪","arthropod","a_claw2",5,2,0,12,0,0,0,"钳击伤害 +12"),
            new EvolutionNode("s_mirror_shell","镜壳回响","special","s_crystal",5,0,0,0,3,-8,0,"受近身攻击时按被护甲和护壳抵消的伤害反弹；反震打断敌人。速度 -8"),
            new EvolutionNode("m_tent","触手","mollusk","base",2,0,0,1,0,0,0,"扩大攻击范围"),
            new EvolutionNode("m_ink","墨囊","mollusk","m_tent",3,0,0,0,2,0,0,"冲刺时留下减速墨雾"),
            new EvolutionNode("m_sucker","吸盘","mollusk","m_tent",3,0,0,0,0,0,0,"自动进食间隔由 0.48 秒缩短至 0.26 秒"),
            new EvolutionNode("m_color","变色皮","mollusk","m_ink",4,0,0,0,0,0,0,"静止时降低敌人索敌范围"),
            new EvolutionNode("m_beak","喙嘴","mollusk","m_tent",4,0,0,6,0,0,0,"攻击无视部分护甲"),
            new EvolutionNode("m_bigeye","巨型眼球","mollusk","m_ink",5,0,0,0,0,0,0,"大幅扩大拾取感知范围"),
            new EvolutionNode("m_kraken","深渊形态","mollusk","m_beak,m_color",7,0,40,15,0,0,0,"生命、攻击与触手范围提升"),
            new EvolutionNode("m_smoke_grasp","缠身墨雾","mollusk","m_ink",4,0,0,0,0,0,0,"墨雾范围扩大；雾中的敌人持续受伤并减速"),
            new EvolutionNode("v_spine","脊椎","vertebrate","base",2,0,5,0,0,2,0,"生命 +5，速度 +2"),
            new EvolutionNode("v_jaw","颌骨","vertebrate","v_spine",3,0,0,4,0,0,0,"撕咬伤害 +4"),
            new EvolutionNode("v_limb","四肢","vertebrate","v_spine",3,0,0,0,0,3,0,"速度 +3"),
            new EvolutionNode("v_claw","利爪","vertebrate","v_spine",4,0,0,6,0,0,0,"攻击叠加流血；移动中的猎物失血更快"),
            new EvolutionNode("v_fang","毒牙","vertebrate","v_spine",5,0,0,3,0,0,0,"攻击叠加最多 3 层毒，持续 5 秒"),
            new EvolutionNode("v_hemorrhage","裂创追猎","vertebrate","v_claw",5,0,0,5,0,2,0,"攻击流血目标追加伤害；流血最多叠 3 层，追击时加速失血"),
            new EvolutionNode("v_toxin_sac","蚀骨毒囊","vertebrate","v_fang",5,0,0,4,0,0,0,"毒层上限升至 5；中毒猎物死亡时把毒扩散给附近目标"),
            new EvolutionNode("v_wing","翅膀","vertebrate","v_limb",5,0,0,0,0,5,0,"冲刺时间由 0.22 延长至 0.32 秒"),
            new EvolutionNode("v_dragon","龙化形态","vertebrate","v_fang,v_wing",8,0,30,20,10,10,0,"强力终局形态"),
            new EvolutionNode("s_absorb","吸收强化","special","base",2,0,10,0,0,0,0,"食用猎物时每口额外恢复 2 点生命"),
            new EvolutionNode("s_photo","光合作用","special","s_absorb",3,0,0,0,0,0,2,"持续恢复生命"),
            new EvolutionNode("s_crystal","晶体外壳","special","base",4,0,0,0,6,0,0,"受近身攻击时反弹伤害，并将护甲抵消的伤害转为反震"),
            new EvolutionNode("s_fungus","真菌共生","special","s_absorb",3,0,20,0,0,0,1,"生命 +20，持续恢复"),
            new EvolutionNode("s_gorge","盛宴代谢","special","s_absorb",4,0,0,0,0,0,0,"每口肉使攻击和移速短暂提高；吃肉增加气味，容易引来掠食者"),
            new EvolutionNode("s_chaos","混沌形态","special","s_crystal,s_fungus",7,0,30,12,8,8,0,"仅零蟹化可解锁"),
            new EvolutionNode("h_pistol_shrimp","手枪虾螯","arthropod","a_claw2",5,2,0,20,0,0,0,"15 次击杀后显现；每 1.2 秒发射冲击波",true),
            new EvolutionNode("h_jellyfish_immortal","灯塔水母","special","base",4,0,30,0,0,0,5,"吃完十份猎物后显现；抵挡一次死亡",true),
            new EvolutionNode("h_tardigrade","水熊虫","special","s_absorb",6,0,40,0,15,0,0,"踏足四区后显现；生命 +40，护甲 +15",true),
            new EvolutionNode("h_chimera","奇美拉","special","s_chaos",8,0,50,25,15,15,5,"三条进化路线交汇后显现",true),
            new EvolutionNode("h_primordial","原初之泥","special","base",0,0,40,15,10,20,3,"零蟹化且击杀二十次后显现",true),
            new EvolutionNode("v_toxin_bloom","毒囊增殖","vertebrate","v_toxin_sac",5,0,0,3,0,0,0,"毒层上限升至 7；毒爆波及更远目标，主动毒刺一次施加 3 层"),
            new EvolutionNode("s_reversal_spines","逆棘镜壳","special","s_mirror_shell",5,0,10,0,2,-3,0,"主动招架延长；反震伤害提高，但身体更加迟缓"),
            new EvolutionNode("v_hunt_instinct","猎隙本能","vertebrate","v_hemorrhage",5,0,0,4,0,2,0,"追猎突袭可叠加两层流血；突袭距离与伤害提高"),
            new EvolutionNode("m_blacktide","黑潮囊","mollusk","m_smoke_grasp",5,0,0,0,0,0,0,"主动喷吐的墨雾扩大并延长；雾中的猎物持续失血"),
            new EvolutionNode("s_apex_appetite","无底胃","special","s_gorge",5,0,12,0,0,0,0,"盛宴上限提升至五层；主动吞食强化更久，同时释放更浓的气味"),
        };

        public static readonly Dictionary<string, EvolutionNode> ById = Nodes.ToDictionary(node => node.Id);
        public static readonly string[] Biomes = { "热带雨林", "干旱沙漠", "冰封苔原", "潮滩与深水" };
        public static readonly string[] CreatureNames = {
            "苔背虾", "腐叶螺", "藤钳蟹",
            "沙甲虫", "骨屑寄居蟹", "荒棘蝎",
            "雪泥螺", "冰骨虾", "霜牙兽",
            "海草鱼", "潮底寄居蟹", "电鳐"
        };
        public static readonly string[] CreatureRoles = { "采食", "食腐", "捕猎" };
    }
}
