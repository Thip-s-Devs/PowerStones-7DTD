#!/usr/bin/env python3
import argparse
from pathlib import Path
"""Генерирует Config/buffs.xml. Запуск из корня мода: python3 Tools/gen_buffs.py

Схема: C# (Runtime.cs) раскладывает суммарное значение канала в биты и пишет CVar $ps_<канал>_<2^bit>=0/1.
Здесь на каждый бит — passive_effect с requirement CVarCompare. Так величина произвольная (до 255), а в XML
нет ничего, кроме passive_effect и CVarCompare из справочника (никакого value="@$..." в passive_effect).

Список каналов и порядок = StatChannels.All в Source/Runtime/Totals.cs.
Меняете имя passive_effect — правите ТОЛЬКО таблицу CH ниже и запускаете скрипт заново.
Знак: sign=-1 для снижений (расход, получаемый урон); unit — вес одного шага в единицах passive_effect.
"""
BITS = 8
# канал: [(passive_effect, operation, sign, tags|None)], unit
# [REF] имя есть в справочнике §4.5;  [MEM] имя из знания игры, в справочнике нет — первым кандидатом на сверку
CH = [
 ("resource_yield",  .01, [("HarvestCount", "perc_add", +1, "allHarvest")]),                        # REF
 ("block_damage",    .01, [("BlockDamage", "perc_add", +1, None)]),                                 # REF
 ("head_damage",     .01, [("HeadshotDamageModifier", "perc_add", +1, None)]),                      # REF
 ("food_drain",      .01, [("FoodChangeOT", "perc_add", -1, None)]),                                # REF
 ("water_drain",     .01, [("WaterChangeOT", "perc_add", -1, None)]),                               # REF
 ("stamina_drain",   .01, [("StaminaChangeOT", "perc_add", -1, None)]),                             # REF
 ("tool_wear",       .01, [("DegradationPerUse", "perc_add", -1, None)]),                           # REF
 ("reload_speed",    .01, [("ReloadSpeedMultiplier", "perc_add", +1, None)]),                       # MEM
 ("melee_damage",    .01, [("EntityDamage", "perc_add", +1, "melee")]),                             # REF
 ("ranged_damage",   .01, [("EntityDamage", "perc_add", +1, "ranged")]),                            # REF
 ("damage",          .01, [("EntityDamage", "perc_add", +1, None)]),                                # REF
 ("move_speed",      .01, [("WalkSpeed", "perc_add", +1, None), ("RunSpeed", "perc_add", +1, None),
                           ("CrouchSpeed", "perc_add", +1, None)]),                                 # REF
 ("run_speed",       .01, [("RunSpeed", "perc_add", +1, None)]),                                    # REF
 ("max_health",      .01, [("HealthMax", "perc_add", +1, None)]),                                   # REF
 ("damage_taken",    1.0, [("GeneralDamageResist", "base_add", +1, None)]),                         # REF (очки сопротивления = %)
 ("experience",      .01, [("PlayerExpGain", "perc_add", +1, None)]),                               # MEM
 ("trade",           .01, [("BarteringBuying", "perc_add", -1, None), ("BarteringSelling", "perc_add", +1, None)]),  # MEM
 ("health_regen",    .1,  [("HealthChangeOT", "base_add", +1, None)]),                              # REF (HP/с, шаг 0.1)
 ("loot_stage",      .01, [("LootStage", "perc_add", +1, None)]),                                   # имя подтверждено по Data/Config
]

def fmt(x):
    s = ("%.4f" % x).rstrip("0").rstrip(".")
    if s.startswith("0."): s = s[1:]
    elif s.startswith("-0."): s = "-" + s[2:]
    return s

out = []
w = out.append
w('<?xml version="1.0" encoding="UTF-8" ?>')
w('<!-- СГЕНЕРИРОВАНО Tools/gen_buffs.py — не править руками. -->')
w('<!-- Статы камней: C# пишет биты суммы в CVar $ps_<канал>_<1|2|4|..|128>; каждый бит = passive_effect + CVarCompare. -->')
w('<configs>')
w('  <append xpath="/buffs">')
w('    <buff name="buffPowerStoneStats" name_key="buffPowerStoneStatsName" description_key="buffPowerStoneStatsDesc" hidden="true" remove_on_death="true">')
w('      <stack_type value="ignore"/>')
w('      <duration value="0"/>')
for ch, unit, effects in CH:
    w('      <effect_group name="ps_%s">' % ch)
    for bit in range(BITS):
        for name, op, sign, tags in effects:
            val = fmt(sign * unit * (1 << bit))
            t = ' tags="%s"' % tags if tags else ''
            w('        <passive_effect name="%s" operation="%s" value="%s"%s>' % (name, op, val, t))
            w('          <requirement name="CVarCompare" cvar="$ps_%s_%d" operation="GT" value="0"/>' % (ch, 1 << bit))
            w('        </passive_effect>')
    w('      </effect_group>')
w('    </buff>')
w('')
w('    <!-- «Новая жизнь»: видимый дебаф перезарядки, 200 с. C# ровно через 200 с реального времени снимает его сам. -->')
w('    <buff name="buffPowerStoneNewLifeCD" name_key="buffPowerStoneNewLifeCDName" description_key="buffPowerStoneNewLifeCDDesc"')
w('          tooltip_key="buffPowerStoneNewLifeCDTooltip" icon="ui_game_symbol_add" icon_color="220,60,60" remove_on_death="false">')
w('      <stack_type value="ignore"/>')
w('      <duration value="200"/>')
w('    </buff>')
w('')
w('    <!-- Отклик на изучение камня: звук только себе и подсказка. C# добавляет бафф, когда заготовка стала камнем. -->')
w('    <buff name="buffPowerStoneStudied" name_key="buffPowerStoneStudiedName" description_key="buffPowerStoneStudiedDesc"')
w('          tooltip_key="buffPowerStoneStudiedTooltip" icon="ui_game_symbol_add">')
w('      <stack_type value="ignore"/>')
w('      <duration value="1"/>')
w('      <effect_group>')
w('        <triggered_effect trigger="onSelfBuffStart" action="PlaySound" sound="nerd_outfit_perk" play_in_head="true"/>')
w('      </effect_group>')
w('    </buff>')
w('')
w('    <!-- Зелье удачи (Stoneluck): +10% к базовой удаче, 6 минут. Эффекта в XML нет: C# проверяет наличие баффа при изучении камня.')
w('         stack_type=replace: повторное употребление обновляет таймер, силу не увеличивает. Бафф сохраняется игрой вместе с игроком. -->')
w('    <buff name="buffPowerStoneLuckPotion" name_key="buffPowerStoneLuckPotionName" description_key="buffPowerStoneLuckPotionDesc"')
w('          tooltip_key="buffPowerStoneLuckPotionTooltip" icon="ui_game_symbol_add" icon_color="90,220,120" remove_on_death="true">')
w('      <stack_type value="replace"/>')
w('      <duration value="360"/>')
w('    </buff>')
w('  </append>')
w('</configs>')
parser = argparse.ArgumentParser(description="Generate or verify Mod/Config/buffs.xml")
parser.add_argument("--check", action="store_true", help="compare generated content without writing")
args = parser.parse_args()
target = Path(__file__).resolve().parents[1] / "Config" / "buffs.xml"
generated = "\n".join(out) + "\n"
if args.check:
    if not target.is_file():
        raise SystemExit("buffs.xml is missing: %s" % target)
    existing = target.read_text(encoding="utf-8-sig")
    if existing.replace("\r\n", "\n") != generated:
        raise SystemExit("buffs.xml is out of date; run python Mod/Tools/gen_buffs.py")
    print("buffs.xml: up to date (%d lines, %d passive_effect)" % (len(out), sum(l.strip().startswith("<passive_effect") for l in out)))
else:
    target.write_text(generated, encoding="utf-8", newline="\n")
    print("buffs.xml: %d строк, %d passive_effect" % (len(out), sum(l.strip().startswith("<passive_effect") for l in out)))
