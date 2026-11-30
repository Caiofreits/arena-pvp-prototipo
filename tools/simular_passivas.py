#!/usr/bin/env python3
"""
Simulação de equilíbrio das passivas (30/11).

Modelo simples de uma troca 1x1 de 10 s no nível 6, sem itens:
- o campeão usa ataques básicos sem parar e as habilidades 1 e 2 assim que recarregam (todas acertam);
- o adversário de referência causa 1.500 de dano em 10 s: 10 básicos corpo a corpo de 90 e 3 habilidades de 200;
- o alvo de referência tem 2.160 de vida e fica abaixo de 50% na metade final da troca.

Cada passiva vira dano a mais (ataque) ou dano evitado, escudo e cura (defesa). Efeitos de controle e de
velocidade viram dano equivalente, com a régua do GDD de especiais de controle (1 s preso = 150 de dano).
Valor da troca = (dano causado / dano sem passivas) × (vida efetiva / vida) − 1.

Uso: python3 tools/simular_passivas.py   (lê Assets/Resources/Conteudo/Personagens/*.json)
Os números das passivas espelham Assets/Scripts/Core/Combat/PassiveRules.cs.
"""
import glob
import json
import math
import os

LEVEL = 6
SECONDS = 10.0
DMG_SCALE = 1 + 0.03 * (LEVEL - 1)
CD_SCALE = 0.9 ** 2          # níveis 3 e 6
HP_SCALE = 1 + 0.04 * (LEVEL - 1)
INCOMING = 1500.0
INCOMING_BASICS = 10
INCOMING_BASIC = 90.0
INCOMING_ABILITIES = 3
TARGET_HP = 2160.0
DPS_IN = INCOMING / SECONDS
ROOT_VALUE = 150.0           # 1 s preso
SLOW_VALUE = 150.0           # 100% de lentidão por 1 s (20% por 1 s = 30)

ROOT = os.path.join(os.path.dirname(__file__), "..", "Assets", "Resources", "Conteudo", "Personagens")


def load():
    champs = {}
    for path in glob.glob(os.path.join(ROOT, "*.json")):
        with open(path, encoding="utf-8") as f:
            d = json.load(f)
        c = d["champion"]
        abil = {a["id"]: a for a in d["abilities"]}
        champs[c["id"]] = {
            "name": c["name"],
            "cls": c["championClass"] + (" / " + c["secondaryClass"] if c.get("secondaryClass") else ""),
            "hp": c["healthLevel1"] * HP_SCALE,
            "basic": c["basicAttack"]["damage"] * DMG_SCALE,
            "interval": c["basicAttack"]["interval"],
            "range": c["basicAttack"]["range"],
            "abilities": [abil[a] for a in c["abilities"]],
            "special": abil.get(c["special"]),
            "passives": c["passives"],
        }
    return champs


def hits_of(a):
    shape = a["shape"]
    if shape in ("GroundRain", "LineBursts"):
        return max(1, a.get("hits", 1))
    if shape == "SelfPulse" and a.get("tickInterval", 0) > 0:
        return max(1, math.ceil(a.get("duration", 0) / a["tickInterval"] - 1e-3))
    return 1


def casts_of(a):
    cd = a["cooldown"] * CD_SCALE
    return 1 + int((SECONDS - 0.5) // cd)


def baseline(c):
    basics = int(SECONDS / c["interval"])
    per_cast = [a["baseDamage"] * DMG_SCALE * hits_of(a) for a in c["abilities"]]
    casts = [casts_of(a) for a in c["abilities"]]
    abil_dmg = sum(p * n for p, n in zip(per_cast, casts))
    return {
        "basics": basics,
        "basic_dmg": basics * c["basic"],
        "per_cast": per_cast,
        "casts": casts,
        "abil_dmg": abil_dmg,
        "total": basics * c["basic"] + abil_dmg,
    }


def low_hp_time(c, threshold):
    """Segundo em que a vida cai abaixo do limite na troca, ou None se não cai."""
    lost_to_reach = (1 - threshold) * c["hp"]
    if lost_to_reach >= INCOMING:
        return None
    return lost_to_reach / DPS_IN


def remaining(t, effect):
    return 0.0 if t is None else max(0.0, min(effect, SECONDS - t))


def passive_value(pid, c, b):
    """(dano a mais, defesa) da passiva nesta troca."""
    o = d = 0.0
    basic = c["basic"]
    a1, a2 = b["per_cast"]
    n1, n2 = b["casts"]
    hp = c["hp"]
    if pid == "metal_rubro":
        procs = min(b["basics"] // 5, int(SECONDS // 5) + 1)
        o = procs * (50 * DMG_SCALE + 0.2 * SLOW_VALUE)
    elif pid == "avental_de_forja":
        d = (1 + int(SECONDS // 16)) * 0.06 * hp
    elif pid == "peso_na_ponta":
        procs = min(n1 + n2, int(SECONDS // 5) + 1)
        o = procs * basic * (0.30 + 0.10 * 1.3)
    elif pid == "corrente_de_guerra":
        d = 0.10 * 4 * DPS_IN     # média de 2 cargas por 4 s
    elif pid == "sem_descanso":
        # cargas sobem em 5 golpes; média ~+24% de velocidade de ataque no resto da troca
        o = b["basic_dmg"] * 0.16 * 0.8
    elif pid == "segundo_folego":
        o = 0.3 * (a1 + a2) * 3 / 10   # abate em ~30% das trocas
    elif pid == "ressonancia":
        procs = min(n1 + n2, int(SECONDS // 6) + 1)
        o = procs * 40 * DMG_SCALE
    elif pid == "corpo_de_bronze":
        d = 0.20 * 3 * DPS_IN
    elif pid == "arremesso_medido":
        procs = int(SECONDS // 4) + 1
        o = procs * 0.30 * max(basic, a1 * 0.5)
    elif pid == "mensageira":
        d = 0.25 * 1.5 * SLOW_VALUE
    elif pid == "toxina":
        procs = min(b["basics"] // 3, int(SECONDS // 4) + 1)
        o = procs * basic * 0.25 * 1.3   # anti-cura: +30% do valor
    elif pid == "pele_de_vibora":
        t = low_hp_time(c, 0.4)
        d = 0 if t is None else 1.0 * DPS_IN * 0.6 + 0.2 * 1.5 * SLOW_VALUE
    elif pid == "sem_rosto":
        procs = int(SECONDS // 8) + 1
        o = procs * basic * 0.5     # crítico = +50%
    elif pid == "sentenca_cumprida":
        o = 0.3 * a1 * 0.5
        d = 0.3 * 1.5 * DPS_IN
    elif pid == "olho_de_falcao":
        o = (int(SECONDS // 8) + 1) * 3 / c["interval"] * basic * 0.15 * (1 if c["range"] >= 6 else 0.4)
    elif pid == "alvo_parado":
        o = (int(SECONDS // 6) + 1) * 3 / (c["abilities"][1]["cooldown"] * CD_SCALE) * a2
    elif pid == "cano_curto":
        o = (int(SECONDS // 4) + 1) * basic * 0.20 * 0.6   # perto em ~60% das vezes
        d = (int(SECONDS // 4) + 1) * 0.1 * SLOW_VALUE * 0.6
    elif pid == "polvora_de_reserva":
        t = low_hp_time(c, 0.4)
        o = 0 if t is None else 0.5 * a1
        d = 0 if t is None else 0.15 * 2 * SLOW_VALUE
    elif pid == "frio_que_prende":
        o = (int(SECONDS // 12) + 1) * 0.4 * ROOT_VALUE
    elif pid == "veu_de_bruma":
        d = 0.06 * hp
    elif pid == "raio_saltitante":
        procs = min(b["basics"] // 4, int(SECONDS // 4) + 1)
        o = procs * basic * 0.6 * 0.5   # outro inimigo perto em ~metade das trocas
    elif pid == "para_raios":
        t = low_hp_time(c, 0.4)
        o = 0 if t is None else 50 * DMG_SCALE + 0.2 * SLOW_VALUE
    elif pid == "tinta_fresca":
        o = 0.12 * 3 / 10 * b["total"] * (int(SECONDS // 8) + 1)
    elif pid == "pergaminho_de_protecao":
        d = 0.06 * hp
    elif pid == "seiva_viva":
        d = min(n1 + n2, int(SECONDS // 6) + 1) * 0.03 * hp
    elif pid == "espinhos_de_defesa":
        procs = int(SECONDS // 6) + 1
        o = procs * (15 * DMG_SCALE + 0.1 * SLOW_VALUE)
    elif pid == "luz_que_revela":
        d = 0.3 * 2 * DPS_IN * 0.5   # só pesa contra invisíveis
    elif pid == "chama_constante":
        d = (int(SECONDS // 10) + 1) * 0.03 * hp
    elif pid == "faro_de_sangue":
        o = 0.10 * 4 / 10 * b["total"] + 0.5 * a1 * 3 / (c["abilities"][0]["cooldown"] * CD_SCALE)
    elif pid == "fera_acuada":
        t = low_hp_time(c, 0.5)
        d = 0 if t is None else 0.25 * basic * remaining(t, 4) / c["interval"]
    elif pid == "embalo":
        o = 0.30 * basic + 0.15 * 2 * SLOW_VALUE * 0.5
    elif pid == "couro_de_bronze":
        d = (int(SECONDS // 10) + 1) * 0.15 * 3 * DPS_IN
    elif pid == "parede_rubra":
        d = (int(SECONDS // 12) + 1) * 0.06 * hp
    elif pid == "runa_viva":
        o = min(b["basics"], 3 * n2) * basic * 0.30 * 0.6
    elif pid == "escudo_partido":
        t = low_hp_time(c, 0.5)
        d = 0 if t is None else 0.15 * remaining(t, 4) * DPS_IN   # aliados ficam de fora no 1x1
    elif pid == "guarda_costas":
        d = (int(SECONDS // 12) + 1) * 0.06 * hp * 0.7
    elif pid == "volta_da_machadinha":
        o = min(n1, int(SECONDS // 7) + 1) * a1 * 0.3
    elif pid == "lenhador":
        o = min(b["basics"] // 5 + 1, int(SECONDS // 6) + 1) * basic * (0.40 + 0.15 * 1.4)
    elif pid == "atras_da_lanca":
        o = 0.20 * a2 + 4 / (c["abilities"][1]["cooldown"] * CD_SCALE) * a2
    elif pid == "furia_da_tempestade":
        o = 0.3 * (0.10 + 0.15) * 4 / 10 * b["total"]
    elif pid == "brilho_remanescente":
        o = (int(SECONDS // 8) + 1) * (0.3 * SLOW_VALUE + 2 / (c["abilities"][0]["cooldown"] * CD_SCALE) * basic * 0.4)
    elif pid == "entre_estrelas":
        d = (int(SECONDS // 9) + 1) * 0.20 * 1.5 * DPS_IN
    elif pid == "mira_paciente":
        o = 2 * 0.30 * max(basic, a1 * 0.6)
    elif pid == "silenciador":
        d = 1.0 * DPS_IN * 0.7
    elif pid == "sangue_fervendo":
        # vida cai de 100% até o fim da troca: média de metade do bônus final
        end_frac = max(0.0, 1 - INCOMING / hp)
        o = b["total"] * 0.5 * min(0.12, int((1 - end_frac) / 0.1) * 0.02)
    elif pid == "transfusao":
        d = (int(SECONDS // 8) + 1) * 0.03 * hp
    elif pid == "tres_golpes":
        o = min(b["basics"] // 3, int(SECONDS // 3) + 1) * basic * 0.40
    elif pid == "mente_calma":
        o = 2 * 3 / c["interval"] * basic * 0.15
    elif pid == "salto_inquieto":
        o = 2 * a1 * 0.5 * 0.6   # os saltos extras (metade do dano) também reposicionam; ~60% acertam algo útil
    elif pid == "rastro_eletrico":
        o = (int(SECONDS // 4) + 1) * basic * 0.20   # ~4 cargas entre um golpe e outro
    elif pid == "runa_gravada":
        o = min(b["basics"] // 3, int(SECONDS // 6) + 1) * 40 * DMG_SCALE
    elif pid == "distancia_segura":
        d = 0.25 * 1.5 * SLOW_VALUE
    # Passivas antigas (Torvak, Nyra, Art e Borun), para comparar.
    elif pid == "furia":
        t = low_hp_time(c, 0.4)
        o = 0.15 * remaining(t, 5) / 10 * b["total"]
    elif pid == "pele_de_ferro":
        d = 0.10 * 3 * DPS_IN
    elif pid == "sede_de_batalha":
        d = 0.3 * 0.12 * hp
    elif pid == "avanco":
        d = 0.3 * 0.2 * 2 * SLOW_VALUE
    elif pid == "sombra_imovel":
        o = 0.5 * basic
    elif pid == "instinto_de_caca":
        o = 0.10 * 4 / 10 * b["total"]
    elif pid == "eco_arcano":
        o = 0.20 * max(a1, a2)
    elif pid == "escudo_de_mana":
        t = low_hp_time(c, 0.3)
        d = 0 if t is None else 0.10 * hp
    elif pid == "fluxo":
        o = 3 * 1 / (c["abilities"][0]["cooldown"] * CD_SCALE) * (a1 + a2) / 2
    elif pid == "casca_milenar":
        t = low_hp_time(c, 0.5)
        d = 0.15 * remaining(t, 4) * DPS_IN
    elif pid == "memoria_das_eras":
        d = 0.05 * INCOMING
    else:
        raise KeyError(pid)
    return o, d


def main():
    champs = load()
    rows = []
    for cid, c in champs.items():
        b = baseline(c)
        o_total = d_total = 0.0
        parts = []
        for p in c["passives"]:
            o, d = passive_value(p, c, b)
            g = (1 + o / b["total"]) * (1 + d / c["hp"]) - 1
            parts.append((p, g))
            o_total += o
            d_total += d
        gain = (1 + o_total / b["total"]) * (1 + d_total / c["hp"]) - 1
        rows.append((gain, cid, c, parts))
    rows.sort(reverse=True)
    print(f"{'Campeão':32} {'Classe':24} {'Total':>6}  Passivas (ganho de cada uma)")
    for gain, cid, c, parts in rows:
        detail = ", ".join(f"{p} {g * 100:.1f}%" for p, g in parts)
        print(f"{c['name'][:32]:32} {c['cls'][:24]:24} {gain * 100:5.1f}%  {detail}")
    own = [r for r in rows if len(r[2]["passives"]) == 2 and r[1] != "borun"]
    per_passive = [g for r in own for _, g in r[3]]
    print()
    print(f"Passivas novas: média {sum(per_passive) / len(per_passive) * 100:.1f}% por passiva, "
          f"de {min(per_passive) * 100:.1f}% a {max(per_passive) * 100:.1f}%")
    outside = [(p, g) for r in own for p, g in r[3] if g < 0.03 or g > 0.07]
    if outside:
        print("Fora da faixa de 3% a 7%: " + ", ".join(f"{p} {g * 100:.1f}%" for p, g in outside))


if __name__ == "__main__":
    main()
