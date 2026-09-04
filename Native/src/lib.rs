use csbindgen::csbindgen;

/// 伤害计算示例：暴击判定 + 附魔加成
#[csbindgen]
pub fn apply_damage(hp: i32, damage: i32, crit_rate: f64, crit_multiplier: f64) -> i32 {
    let crit = if rand_bool(crit_rate) { crit_multiplier } else { 1.0 };
    let final_damage = (damage as f64 * crit) as i32;
    (hp - final_damage).max(0)
}

fn rand_bool(rate: f64) -> bool {
    // TODO: 替换为框架级 RNG
    rate > 0.5
}
