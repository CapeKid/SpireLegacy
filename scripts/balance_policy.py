"""Targeted balance overrides shared by authoring regeneration and release updates."""
CARD_OVERRIDES = {
    'study': dict(rarity='UNCOMMON', draw=0, upgradeMagic=0, exhaust=True, special='lesson', specialAmount=3, upgradeSpecial=0),  # Pays off after 3 combats
    'ranger_perch_discipline': dict(power='retained_attack_energy'),
    'mage_transmutation': dict(draw=0, energy=0, special='transmute'),
    'snipe': dict(damage=10, upgradeDamage=3, special='hand_shot', specialAmount=5, upgradeSpecial=1, retain=False, upgradeCost=False, exhaust=False),  # Retain rework
    'knight_patient_riposte': dict(damage=10, special='unhurt_bonus', specialAmount=6, upgradeSpecial=2, retain=False),  # Retain rework
    'mage_soulfire': dict(poison=0, upgradeMagic=0, special='hex_bonus', specialAmount=8),  # 2.0.13: Weak/Vulnerable payoff
    'challenge': dict(damage=11),
    'ranger_serpent_oil': dict(poison=5, upgradeMagic=3),  # Retain rework
    'knight_serrated_spear': dict(upgradeMagic=1, vulnerable=2),  # 2 Vulnerable (3 upgraded)
    'knight_grand_melee': dict(cost=0, xCost=True, damage=4, hits=1, xHits=1, upgradeDamage=0, upgradeHits=1),  # 3.0.1: X cost, X+1 hits
    'mage_hourglass': dict(special='discount_card', specialAmount=2, upgradeSpecial=0, cost=0),  # Retain rework
    'ranger_scouting': dict(draw=2, discard=1, specialAmount=2),
    'ranger_forest_remedy': dict(block=6, cost=1, upgradeBlock=3, upgradeCost=False),
    'mage_mana_burn': dict(damage=5, upgradeDamage=2, hpLoss=0, exhaust=True, special='arcane_aftershock', specialAmount=5, upgradeSpecial=0),
    'ranger_double_dose': dict(rarity='COMMON', special='poison_twice', specialAmount=3, upgradeSpecial=1, exhaust=False, upgradeCost=False, hits=2, upgradeHits=0),
    'ranger_trail_reset': dict(exhaust=True),
    'mage_slow_incantation': dict(upgradeCost=False, upgradeBlock=2),
    'mage_mana_fountain': dict(energy=0, power='mana_fountain', magic=3, upgradeMagic=1, cost=1),
    'mage_thunderchain': dict(damage=6, hits=1, upgradeDamage=3, special='thunder_splash', specialAmount=3, upgradeSpecial=1),
    'mage_venom_rune': dict(poison=0, upgradeMagic=0, special='skill_weak', specialAmount=1, upgradeDamage=2, upgradeSpecial=0),  # 2.0.13: Hex Rune
    'ranger_razor_fletching': dict(damage=2, hits=2, poison=0, upgradeMagic=0, upgradeDamage=0, special='hit_poison', specialAmount=2, upgradeSpecial=1, upgradeHits=0),
    'ranger_pocket_arsenal': dict(special='pocket_stash', cost=1, draw=1, specialAmount=1, upgradeSpecial=0, exhaust=True, retain=False, upgradeCost=True),  # Retain rework
    'ranger_spring_nock': dict(special='discard_double', specialAmount=1, upgradeSpecial=0),
    'ranger_light_pack': dict(magic=5, upgradeMagic=2),
    'ranger_falcon_courier': dict(special='discard_energy_exhaust', damage=14, exhaust=False, specialAmount=2),
    'mage_eternal_bookmark': dict(cost=2, upgradeCost=True, upgradeMagic=0, power='retained_draw', magic=1),  # Retain rework
    'knight_battlefield_recovery': dict(cost=1, draw=0, heal=0, upgradeMagic=0, special='exhaust_recover', specialAmount=2, upgradeSpecial=1),
    'knight_iron_avalanche': dict(cost=2, specialAmount=14),
    'mage_spellweave': dict(nextDraw=1, upgradeCost=False, upgradeBlock=2),
    'knight_royal_execution': dict(damage=20, upgradeDamage=6, specialAmount=50),  # Retain rework
    'mage_celestial_spear': dict(damage=20, upgradeDamage=8, exhaust=True, special='skill_memory', specialAmount=2),
    'ranger_arrow_cascade': dict(special='chain_volley', specialAmount=4),
    'knight_reforge': dict(block=4, rarity='UNCOMMON', upgradeMagic=0, upgradeBlock=3, draw=0, special='reforge', specialAmount=1, upgradeSpecial=0),  # Draw rework
    'knight_clean_armor': dict(rarity='COMMON', cost=0, xCost=True, block=4, upgradeBlock=1, special='cleanse_x'),  # 3.0.1: X cost
    'knight_second_wind': dict(specialAmount=1, upgradeBlock=0, upgradeSpecial=1),
    'knight_ashen_advance': dict(specialAmount=2, upgradeDamage=4, upgradeSpecial=0),
    'knight_king_s_ransom': dict(energy=0, strength=2, dexterity=1, upgradeMagic=0, upgradeStrength=1, cost=1, exhaust=False),  # 2.0.24: stays in the deck
    'mage_rune_familiar': dict(cost=1, magic=1, upgradeMagic=1, upgradeCost=False),
    'ranger_long_vigil': dict(cost=2, upgradeDamage=3, damage=12, retain=False, special='rhythm_memory'),  # Retain rework
    'ranger_poison_tip': dict(rarity='UNCOMMON', poison=0, upgradeMagic=0, exhaust=True, special='tip_attack', specialAmount=4, upgradeSpecial=2),
    'mage_toxic_cloud': dict(cost=1, poison=0, vulnerable=1, upgradeMagic=1, special='charge_vulnerable', specialAmount=1, upgradeSpecial=0),  # 2.0.13: Withering Cloud
    'mage_rekindle': dict(specialAmount=1),
    'knight_arms_vault': dict(specialAmount=1),
    'ranger_second_quiver': dict(cost=0, hpLoss=0, draw=0, energy=0, special='reload_attacks', specialAmount=2, upgradeSpecial=1, upgradeMagic=0, upgradeDraw=-1, exhaust=True),
    'volley': dict(damage=3, upgradeDamage=1, upgradeHits=0, special='intent_block', specialAmount=0),  # Arrow for Arrow
    'mage_returned_prophecy': dict(cost=1, draw=0, upgradeMagic=0, special='exhume_next_turn', specialAmount=1, upgradeSpecial=0, upgradeCost=True),
    'mage_ash_reading': dict(cost=0, hpLoss=0, draw=1, upgradeMagic=1, exhaust=True, upgradeCost=False),
    'mage_geode_ward': dict(block=12, upgradeBlock=3, special='overload_discount', retain=False, specialAmount=1, upgradeSpecial=0),  # Retain rework
    'knight_battle_meditation': dict(rarity='COMMON', draw=0, upgradeDiscard=0, discard=0, vigor=4, upgradeMagic=2, special='scry', specialAmount=3, upgradeSpecial=2),  # Draw rework
    'mage_mana_shield': dict(block=1, upgradeBlock=2, special='charge_block', specialAmount=2, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'mage_grand_thesis': dict(cost=1, draw=2, nextEnergy=1, upgradeMagic=1, upgradeDraw=0, upgradeSpecial=0),
    'mage_grand_incantation': dict(cost=0, xCost=True, hits=2, xHits=2),  # 3.0.1: X cost, 2X+2 hits
    'mage_woven_incantation': dict(magic=7, upgradeMagic=2),
    'mage_perfect_ward': dict(cost=2, block=5, upgradeBlock=0, power='intangible', magic=1, upgradeMagic=0, upgradeRetain=False, upgradeCost=True),
    'ranger_perfect_timing': dict(cost=3, magic=1, upgradeMagic=0, upgradeCost=True),
    'ranger_tripwire': dict(block=4, upgradeBlock=3, upgradeMagic=0),
    'mage_chilling_words': dict(block=2, weak=1, special='scry', specialAmount=2),
    'mage_frost_ring': dict(upgradeDamage=3, upgradeMagic=0),
    'knight_merciless': dict(upgradeDamage=3, upgradeMagic=0, upgradeNoExhaust=False),
    'mage_hex_rain': dict(upgradeDamage=3, upgradeMagic=0, damage=5, vulnerable=1),
    'mage_frozen_spear': dict(damage=10, weak=2, upgradeDamage=4),
    'knight_guardian_angel': dict(cost=2, magic=1, upgradeMagic=0, upgradeCost=True),
    'mage_astral_mantle': dict(cost=1, magic=1, upgradeMagic=0, upgradeCost=False, upgradeInnate=True),
    'mage_blood_to_mana': dict(upgradeMagic=1, hpLoss=3, energy=1, special='charge_gain', specialAmount=1),
    'ranger_escape_route': dict(upgradeMagic=0, exhaust=True, upgradeNoExhaust=True),
    'mage_kindle': dict(block=2, upgradeBlock=0, upgradeSpecial=1),
    'mage_overcharge': dict(draw=0, nextEnergy=1, specialAmount=1, upgradeMagic=1, upgradeSpecial=0, exhaust=True, hpLoss=0),
    'mage_ember_dart': dict(retain=False, special='charged_damage', specialAmount=3, damage=1, upgradeDamage=1, upgradeSpecial=1),  # Draw rework
    'mage_spell_notes': dict(draw=0, discard=0, special='transcribe', specialAmount=2, upgradeMagic=0, upgradeSpecial=0, retain=False),
    'mage_inferno_wave': dict(upgradeDamage=4, damage=10, special='arcane_aftershock', specialAmount=4),
    'mage_rune_storm': dict(upgradeMagic=0, upgradePower='rune_storm_plus', power='rune_storm'),
    'ranger_poisoned_arsenal': dict(upgradeMagic=0, upgradeCost=True),
    'mage_rune_detonation': dict(damage=6, upgradeDamage=3, special='charged_energy', specialAmount=1, upgradeSpecial=0, retain=False),  # Retain rework
    'mage_moonstone_lance': dict(cost=1, damage=5, upgradeDamage=2, specialAmount=2, upgradeSpecial=1, retain=False, special='overload_vulnerable'),
    'knight_forge_memory': dict(cost=1, block=0, power='exhaust_vigor', magic=3, upgradeMagic=1, upgradeCost=False),
    'ranger_ghost_luggage': dict(cost=2, block=0, power='discard_return', magic=1, upgradeMagic=0, upgradeCost=True),
    'mage_cleanse_sigil': dict(block=0, upgradeBlock=0, special='cleanse_charge', specialAmount=2, upgradeSpecial=0, upgradeCost=True),
    'nova': dict(cost=2, damage=12, upgradeDamage=4, aoe=True, special='charge_burst', specialAmount=6, upgradeSpecial=2),
    'knight_siege_tomorrow': dict(cost=1, upgradeCost=False, upgradeNextBlock=5, nextEnergy=2),
    'mage_comet_calendar': dict(cost=1, upgradeCost=False, nextEnergy=2, nextDraw=3, upgradeNextDraw=1),
    'ranger_assassinate': dict(exhaust=False),
    'oath': dict(strength=2),
    'knight_salvage_guard': dict(special='exhaust_block', specialAmount=2, upgradeSpecial=1),
    'heirloom_blade': dict(special='heirloom_growth', specialAmount=1, upgradeSpecial=1),
    'ranger_tracking_rhythm': dict(magic=3),
    'ranger_owl_watch': dict(magic=3),
    'mage_time_pocket': dict(draw=2, upgradeMagic=0, upgradeDraw=1),  # 2.0.12: retain 1 turn even upgraded
    'ranger_patient_hunter': dict(vigor=5),
    'ranger_pocket_wind': dict(block=5),
    'ranger_loose_fletching': dict(damage=6),
    'birthright': dict(damage=12),  # 2.0.22: power moved into each class's conditional damage
    'knight_ancestral_salvage': dict(special='exhume_attack', specialAmount=4, upgradeSpecial=2, cost=1),
    'knight_phoenix_forge': dict(power='exhaust_burst', magic=15, upgradeMagic=0, upgradeInnate=True),
    'knight_iron_furnace': dict(power='status_furnace', magic=5, upgradeMagic=2),
    'mage_archmage_thesis': dict(cost=2, block=0, upgradeBlock=0, power='skill_echo', magic=1, upgradeMagic=0, upgradeCost=True),
    'ranger_hunt_without_end': dict(cost=2, vigor=0, power='hunt_momentum', magic=2, upgradeMagic=1, upgradeCost=False),
    'knight_sword_dance': dict(hits=3, rarity='COMMON', retain=False, upgradeDamage=1, upgradeHits=0, damage=2, special='discipline_hits', specialAmount=1),  # Retain rework
    'ranger_rapid_fire': dict(hits=3, retain=False, special='marked_bonus', specialAmount=1, upgradeSpecial=0, upgradeDamage=0, upgradeHits=1),
    'ranger_ricochet': dict(damage=2, cost=2, hits=4, upgradeDamage=1, upgradeHits=0),
    'knight_heavy_harness': dict(block=13, upgradeBlock=3, specialAmount=2),  # 2.0.13: 2 Wounds base, stats-only upgrade
    'knight_reinforce': dict(block=4, nextBlock=4),
    'ranger_finishing_flurry': dict(specialAmount=5, upgradeSpecial=1),
    'knight_sweeping_edge': dict(damage=5, special='sweep_discipline', specialAmount=1, upgradeSpecial=0),
    'ranger_scattershot': dict(damage=4, discard=0, special='discard_damage_all', specialAmount=3, upgradeSpecial=2),
    'knight_long_reach': dict(damage=5, upgradeDamage=3, weak=1, draw=0),
    'knight_executioner_axe': dict(damage=11, hpLoss=2, special='blood_double'),  # 2.0.13: self-HP payoff
    'knight_unbroken_wall': dict(block=20, upgradeBlock=6, upgradeSpecial=1),  # Retain rework
    'bastion': dict(dexterity=2, power='counterguard_plus', magic=1),
    'fireball': dict(damage=14, retain=False, special='overflow_damage_reset', specialAmount=3, upgradeSpecial=1),  # Grows from Arcane Charges wasted above 3
    'retreat': dict(discard=1),
    'knight_vengeful_armor': dict(power='block_retaliate', magic=4),
    'knight_burnished_legacy': dict(magic=3),
    'knight_bulwark': dict(magic=4, upgradeMagic=2, power='blood_block'),
    'ranger_black_arrow': dict(poison=3, special='discarded_poison', specialAmount=2),
    'mage_infinite_script': dict(cost=1, power='flow_draw', magic=1, upgradeMagic=0, nextDraw=0, upgradeCost=True),
    'ranger_cruel_precision': dict(magic=3),
    'mage_toxic_theory': dict(magic=1, power='debuff_charge', upgradeMagic=0, upgradeCost=True),
    'ranger_barbed_arrow': dict(poison=2),
    'mage_witchfire': dict(damage=5, poison=0, upgradeMagic=0, special='arcane_aftershock', specialAmount=4),
    'mage_memory_prism': dict(block=0, upgradeBlock=0, retain=False, special='memory_prism', specialAmount=4, upgradeSpecial=2),  # Retain rework
    'meditate': dict(draw=2, upgradeDraw=0),
    'mage_stored_ember': dict(damage=5, special='retain_damage_reset', specialAmount=3, upgradeSpecial=1),  # 2.0.12: growth resets on play
    'mage_crystal_seed': dict(block=5, special='retain_block_reset', specialAmount=3, upgradeSpecial=1),  # 2.0.12: growth resets on play
    'knight_veteran_training': dict(rarity='RARE'),
    'knight_meteor_hammer': dict(damage=4, rarity='UNCOMMON', upgradeDamage=1, upgradeHits=0),
    'knight_blood_price': dict(rarity='UNCOMMON', energy=2, exhaust=True),
    'knight_bloodied_blade': dict(damage=4, hpLoss=2, special='blood_scaling', specialAmount=2),  # 2.0.13: self-HP payoff
    'knight_grit_teeth': dict(block=4),
    'knight_shield_drill': dict(cost=1, block=4),
    'knight_burning_orders': dict(nextDraw=1),
    'mage_spell_threads': dict(rarity='RARE'),
    'reservoir': dict(upgradeCost=True, upgradeMagic=0),  # 2.0.22: Arcane Flow rework
    'surge': dict(rarity='UNCOMMON', cost=1, strength=0, power='charge_persist', magic=1, upgradeMagic=0, upgradeCost=True, ethereal=False),
    'ranger_tailwind': dict(rarity='RARE'),
    'ranger_heartseeker': dict(rarity='UNCOMMON', damage=9, hits=1, vulnerable=2, retain=False, special='marked_bonus', specialAmount=5, upgradeDamage=3, upgradeMagic=0),
    'ranger_snap_shot': dict(rarity='UNCOMMON'),
    'mark': dict(damage=1, rarity='COMMON', upgradeMagic=0),
    'knight_banner_charge': dict(damage=4, aoe=True, vulnerable=2),
    'riposte': dict(damage=6, block=0, upgradeBlock=0, nextBlock=3, upgradeDamage=2, upgradeMagic=1),
    'double': dict(cost=0, damage=1, hits=2),
    'barrier': dict(draw=0, special='charge_gain', specialAmount=1),
    'mage_starfall': dict(damage=5, special='full_charge_bonus', specialAmount=3, upgradeDamage=1, upgradeHits=0),
    'ranger_storm_of_arrows': dict(cost=0, xCost=True, damage=3, hits=1, xHits=1, special='marked_bonus', specialAmount=2, upgradeDamage=0, upgradeHits=1),  # 3.0.1: X cost, X+1 hits
    'ranger_unseen_hunter': dict(cost=1, block=0, power='tools', magic=2, upgradeMagic=0),
    'mage_book_of_embers': dict(power='overload_weak', cost=1, magic=1, upgradeMagic=1, upgradeCost=False),
    'knight_twin_cut': dict(damage=4, block=0, upgradeDamage=1, upgradeHits=0, upgradeBlock=0, special='wounds', specialAmount=1),  # 2.0.13: Status setup
    'knight_iron_resolve': dict(cost=1, block=0, vigor=0, draw=3, upgradeMagic=1, special='wounds', specialAmount=1),  # 2.0.13: Status setup
    'knight_bloodfire_mantle': dict(power='bloodfire', magic=4, upgradeMagic=2),  # 2.0.13: self-HP payoff
    'ranger_sort_quiver': dict(draw=2, discard=1, special='discard_attack_energy', specialAmount=1, upgradeSpecial=0, upgradeMagic=0, upgradeDraw=1, upgradeDiscard=1),  # 2.0.7: refund once per turn; upgrade draws 3, discards 2
    'knight_pommel_knock': dict(damage=5, weak=0, special='discipline_damage', specialAmount=2, upgradeDamage=0, upgradeMagic=0, upgradeSpecial=1),
    'knight_tower_guard': dict(block=5, retain=False, exhaust=False, special='guard_discipline', specialAmount=1, upgradeBlock=3, upgradeSpecial=0),  # 2.0.18: Discipline setup when you already have Block
    'knight_flanking_march': dict(damage=2, nextBlock=2, upgradeDamage=1, upgradeMagic=1),
    'knight_shoulder_check': dict(damage=2, block=1, upgradeDamage=1, upgradeBlock=1),
    'ranger_running_volley': dict(damage=3, hits=2, block=2, upgradeDamage=1, upgradeBlock=1),
    'mage_arcane_missile': dict(upgradeDamage=0, upgradeHits=1),
    'knight_double_guard': dict(upgradeCost=False, upgradeNoExhaust=True),
    'ranger_venom_reserve': dict(upgradeCost=False, specialAmount=4, upgradeSpecial=2, poison=4, upgradeMagic=2, retain=False, exhaust=False, special='discard_poison'),  # Retain rework; discard payoff
    'ranger_empty_quiver': dict(upgradeBlock=0, upgradeSpecial=1),
    'shieldwall': dict(block=8, upgradeBlock=2, special='discipline_block', specialAmount=1, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'valor': dict(strength=0, power='valor_energy', magic=1, upgradeMagic=0),  # 2.0.18: class mechanic deepening
    'knight_last_stand': dict(block=6, upgradeBlock=2, special='discipline_bulwark', specialAmount=3, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'knight_measured_cut': dict(special='discipline_cut_draw', specialAmount=1, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'knight_tactical_pause': dict(retain=True, special='discipline_gain', specialAmount=1, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'ranger_trail_sense': dict(special='rhythm_step', specialAmount=1, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'ranger_deadeye': dict(special='rhythm_vulnerable_first', specialAmount=0, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'ranger_running_shot': dict(special='rhythm_energy', specialAmount=1, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'ranger_crippling_bolt': dict(damage=10, special='vulnerable_bonus', specialAmount=4, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'mage_conduit_lance': dict(hits=4, special='flow_hits', specialAmount=2, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'mage_mystic_echo': dict(draw=0, discard=0, upgradeMagic=0, special='flow_cycle', specialAmount=2, upgradeSpecial=1),  # 2.0.18: class mechanic deepening
    'mage_arcane_refill': dict(draw=2, special='flow_reset', specialAmount=0, upgradeSpecial=0),  # 2.0.18: class mechanic deepening
    'mage_warding_verse': dict(block=1, special='skill_flow_block', specialAmount=3, upgradeSpecial=0, retain=False),  # Retain rework, lowered after 3.0.10
    'ranger_venom_eclipse': dict(upgradeInnate=False, upgradeMagic=3),  # 2.0.23 balance
    'generations': dict(ethereal=True, upgradeCost=False, upgradeNoEthereal=True),  # Ethereal; the upgrade drops Ethereal instead of cost
    'mage_mirror_manuscript': dict(retain=False),  # Retain rework
    'crown_breaker': dict(damage=14, upgradeDamage=4),  # Retain rework
    'hearth_memory': dict(magic=1),  # Retain rework, lowered after 3.0.10
    'mage_sun_in_a_bottle': dict(retain=False, special='overload_memory'),  # Retain rework
    'ranger_ambush': dict(retain=False, special='lone_attack_block', specialAmount=5, upgradeSpecial=3),  # Lie in Wait
    'ranger_watch_the_wind': dict(block=6, upgradeBlock=2, special='discard_guard', specialAmount=3, upgradeSpecial=1),  # Crosswind
    'ranger_forest_oracle': dict(power='every_discard_block', magic=3, upgradeMagic=1),  # Forest Refuge
    'mage_rewrite': dict(draw=0, upgradeMagic=0, special='rewrite', specialAmount=1, upgradeSpecial=0),  # Draw rework
    'ranger_hidden_knife': dict(damage=2, upgradeDamage=2, draw=0, upgradeMagic=0, exhaust=False, special='discard_damage', specialAmount=4, upgradeSpecial=2),  # Draw rework
    'ranger_reposition': dict(block=5, upgradeBlock=3, draw=0, upgradeMagic=0, discard=1, nextEnergy=1),  # Draw rework
}

def balance_card(row):
    row.setdefault('upgradeDraw', -1)
    if row['hits'] > 1:
        row['upgradeDamage'] = min(row['upgradeDamage'], 1)
    row.update(CARD_OVERRIDES.get(row['id'], {}))

def balance_manor(row):
    if row['id'] in ('smith', 'armory'):
        row['maxLevel'] = 2
    if row['id'] in ('library', 'garden'):  # After 3.0.10: levels shorten the wait between bonus turns (Library) or fights (Garden).
        row['maxLevel'] = 4
    if row['id'] == 'vault':
        row['summary'] = '+5% legacy earnings per level, applied after trait bonuses.'

def class_rules(row):
    if row['id'] == 'knight':
        row['summary'] = 'Playing a Skill primes your next Attack for +2 damage on every hit. Attacking consumes the counter.'
    if row['id'] == 'mage':
        row['summary'] = 'Each Skill you spend Energy on grants 1 Arcane Charge, up to 3. Charges carry over between turns. Each Attack you spend Energy on loses 1 charge. At 3 charges, your next paid Attack Overloads: it spends all charges, deals 50% more damage, and draws 2 cards.'
