//! Korlo 玩法算法层：引擎无关纯计算，`#[no_mangle] extern "C"` 导出供 C# P/Invoke。
//! 约定：函数无内部状态、随机数一律由调用方传入（FFI 边界可测）。

/// 目标评分：体积大、距离近者优先（选最高分者为开火目标）。
#[no_mangle]
pub extern "C" fn hit_score(fish_x: f32, fish_y: f32, fish_volume: f32, gun_x: f32, gun_y: f32) -> f32 {
    let dx = fish_x - gun_x;
    let dy = fish_y - gun_y;
    let dist = (dx * dx + dy * dy).sqrt();
    fish_volume / (1.0 + dist)
}

/// 伤害计算（hp 制）：rng ∈ [0,1) 由调用方传入；暴击乘 crit_multiplier。
/// 返回剩余 hp（不低于 0）。
#[no_mangle]
pub extern "C" fn apply_damage(hp: i32, damage: i32, crit_rate: f32, crit_multiplier: f32, rng: f32) -> i32 {
    let mult = if rng < crit_rate { crit_multiplier } else { 1.0 };
    let final_damage = (damage as f32 * mult) as i32;
    (hp - final_damage).max(0)
}
