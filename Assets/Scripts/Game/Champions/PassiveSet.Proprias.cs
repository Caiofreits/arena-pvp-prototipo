using System.Collections.Generic;
using Arena.Core;
using UnityEngine;

namespace Arena.Game
{
    /// <summary>
    /// Passivas próprias dos campeões (aprovadas pelo Caio em 30/11): duas por campeão, uma de luta e uma de
    /// identidade. Os números ficam em <see cref="PassiveRules"/> (Core, com teste); aqui só a aplicação.
    /// Tudo por eventos e timers com dt: nada de Time.time nem alocação por quadro.
    /// </summary>
    public sealed partial class PassiveSet
    {
        // ---------- Ids ----------
        public const string MetalRubro = "metal_rubro";
        public const string AventalDeForja = "avental_de_forja";
        public const string PesoNaPonta = "peso_na_ponta";
        public const string CorrenteDeGuerra = "corrente_de_guerra";
        public const string SemDescanso = "sem_descanso";
        public const string SegundoFolego = "segundo_folego";
        public const string Ressonancia = "ressonancia";
        public const string CorpoDeBronze = "corpo_de_bronze";
        public const string ArremessoMedido = "arremesso_medido";
        public const string Mensageira = "mensageira";
        public const string Toxina = "toxina";
        public const string PeleDeVibora = "pele_de_vibora";
        public const string SemRosto = "sem_rosto";
        public const string SentencaCumprida = "sentenca_cumprida";
        public const string OlhoDeFalcao = "olho_de_falcao";
        public const string AlvoParado = "alvo_parado";
        public const string CanoCurto = "cano_curto";
        public const string PolvoraDeReserva = "polvora_de_reserva";
        public const string FrioQuePrende = "frio_que_prende";
        public const string VeuDeBruma = "veu_de_bruma";
        public const string RaioSaltitante = "raio_saltitante";
        public const string ParaRaios = "para_raios";
        public const string TintaFresca = "tinta_fresca";
        public const string PergaminhoDeProtecao = "pergaminho_de_protecao";
        public const string SeivaViva = "seiva_viva";
        public const string EspinhosDeDefesa = "espinhos_de_defesa";
        public const string LuzQueRevela = "luz_que_revela";
        public const string ChamaConstante = "chama_constante";
        public const string FaroDeSangue = "faro_de_sangue";
        public const string FeraAcuada = "fera_acuada";
        public const string Embalo = "embalo";
        public const string CouroDeBronze = "couro_de_bronze";
        public const string ParedeRubra = "parede_rubra";
        public const string RunaViva = "runa_viva";
        public const string EscudoPartido = "escudo_partido";
        public const string GuardaCostas = "guarda_costas";
        public const string VoltaDaMachadinha = "volta_da_machadinha";
        public const string Lenhador = "lenhador";
        public const string AtrasDaLanca = "atras_da_lanca";
        public const string FuriaDaTempestade = "furia_da_tempestade";
        public const string BrilhoRemanescente = "brilho_remanescente";
        public const string EntreEstrelas = "entre_estrelas";
        public const string MiraPaciente = "mira_paciente";
        public const string Silenciador = "silenciador";
        public const string SangueFervendo = "sangue_fervendo";
        public const string Transfusao = "transfusao";
        public const string TresGolpes = "tres_golpes";
        public const string MenteCalma = "mente_calma";
        public const string SaltoInquieto = "salto_inquieto";
        public const string RastroEletrico = "rastro_eletrico";
        public const string RunaGravada = "runa_gravada";
        public const string DistanciaSegura = "distancia_segura";

        private const int Slot1 = Champion.SlotAbility1;
        private const int Slot2 = Champion.SlotAbility2;
        private const int SlotSp = Champion.SlotSpecial;

        // Listas reutilizadas pelas passivas que procuram alvos (sem alocar).
        private readonly List<Damageable> _enemies = new List<Damageable>();
        private readonly List<Champion> _allies = new List<Champion>();

        // ---------- Estado ----------
        private int _gorvanHits;
        private float _pesoWindow;
        private int _correnteStacks;
        private float _correnteWindow;
        private int _keshStacks;
        private float _keshTime;
        private Damageable _resTarget;
        private float _resTime;
        private Damageable _taviTarget;
        private int _taviCount;
        private Damageable _selnTarget;
        private int _selnCount;
        private bool _selnCritReady;
        private float _falconTime;
        private int _oduyaHits;
        private Damageable _inkTarget;
        private float _inkTime;
        private float _quietTime;
        private bool _scrollGiven;
        private float _feraTime;
        private float _runTime;
        private bool _embaloArmed;
        private float _embaloTime;
        private Damageable _burnTarget;
        private float _burnTime;
        private Damageable _returnTarget;
        private float _returnTime;
        private float _returnAmount;
        private DamageType _returnType;
        private int _lenhadorStacks;
        private float _lenhadorTime;
        private bool _lancaArmed;
        private float _passoTime;
        private bool _miraArmed;
        private int _olwenCount;
        private float _olwenTime;
        private int _nimResets;
        private int _nimRecastsPending;
        private bool _nimHalfJump;
        private float _nimPendingTime;
        private float _nimCharges;
        private Damageable _runeTarget;
        private int _runeCount;
        private float _runeTime;

        // ---------- Ciclo ----------

        private void TickOwn(float dt)
        {
            if (_pesoWindow > 0f) _pesoWindow -= dt;
            if (_correnteWindow > 0f)
            {
                _correnteWindow -= dt;
                if (_correnteWindow <= 0f) _correnteStacks = 0;
            }
            if (_keshTime > 0f)
            {
                _keshTime -= dt;
                if (_keshTime <= 0f) _keshStacks = 0;
            }
            if (_resTime > 0f) _resTime -= dt;
            if (_falconTime > 0f) _falconTime -= dt;
            if (_inkTime > 0f) _inkTime -= dt;
            if (_feraTime > 0f) _feraTime -= dt;
            if (_burnTime > 0f) _burnTime -= dt;
            if (_passoTime > 0f) _passoTime -= dt;
            if (_lenhadorTime > 0f)
            {
                _lenhadorTime -= dt;
                if (_lenhadorTime <= 0f) _lenhadorStacks = 0;
            }
            if (_olwenTime > 0f)
            {
                _olwenTime -= dt;
                if (_olwenTime <= 0f) _olwenCount = 0;
            }
            // Salto de volta não usado a tempo: o próximo salto volta a valer o dano cheio.
            if (_nimPendingTime > 0f)
            {
                _nimPendingTime -= dt;
                if (_nimPendingTime <= 0f) _nimRecastsPending = 0;
            }
            if (_runeTime > 0f)
            {
                _runeTime -= dt;
                if (_runeTime <= 0f) _runeCount = 0;
            }

            // Volta da Machadinha: o segundo golpe sai 1 s depois do primeiro.
            if (_returnTime > 0f)
            {
                _returnTime -= dt;
                if (_returnTime <= 0f && _returnTarget != null && !_returnTarget.IsDead)
                {
                    PassiveHit(_returnTarget, _returnAmount, _returnType);
                    Impact(_returnTarget.transform.position, 0.8f);
                }
                if (_returnTime <= 0f) _returnTarget = null;
            }

            // Pergaminho de Proteção: escudo depois de um tempo sem levar dano.
            if (Has(PergaminhoDeProtecao) && !_scrollGiven)
            {
                _quietTime += dt;
                if (_quietTime >= PassiveRules.Vellum.PergaminhoQuietSeconds)
                {
                    _owner.AddShield(_owner.MaxHealth * PassiveRules.Vellum.PergaminhoShield, PassiveRules.Vellum.PergaminhoSeconds);
                    _scrollGiven = true;
                }
            }

            // Embalo: correr sem parar arma o golpe; parar zera a corrida.
            if (Has(Embalo))
            {
                if (_embaloArmed)
                {
                    _embaloTime -= dt;
                    if (_embaloTime <= 0f) EndEmbalo();
                }
                else if (_owner.Moving && Ready(Embalo))
                {
                    _runTime += dt;
                    if (_runTime >= PassiveRules.Ammon.EmbaloRunSeconds)
                    {
                        _embaloArmed = true;
                        _embaloTime = PassiveRules.Ammon.EmbaloMaxSeconds;
                        _owner.Status.AddSpeedBonus(Embalo, PassiveRules.Ammon.EmbaloSpeed, PassiveRules.Ammon.EmbaloMaxSeconds);
                    }
                }
                else
                {
                    _runTime = 0f;
                }
            }

            // Mira Paciente: parado um tempo, arma o próximo tiro.
            if (Ready(MiraPaciente) && !_miraArmed && _owner.StillTime >= PassiveRules.Fenn.MiraStillSeconds) _miraArmed = true;

            // Rastro Elétrico: carga por segundo andando.
            if (Ready(RastroEletrico) && _owner.Moving)
                _nimCharges = Mathf.Min(PassiveRules.Nim.RastroMaxCharges, _nimCharges + dt);
        }

        private void ResetOwn()
        {
            _gorvanHits = 0;
            _pesoWindow = 0f;
            _correnteStacks = 0;
            _correnteWindow = 0f;
            _keshStacks = 0;
            _keshTime = 0f;
            _resTarget = null;
            _resTime = 0f;
            _taviTarget = null;
            _taviCount = 0;
            _selnTarget = null;
            _selnCount = 0;
            _selnCritReady = false;
            _falconTime = 0f;
            _oduyaHits = 0;
            _inkTarget = null;
            _inkTime = 0f;
            _quietTime = 0f;
            _scrollGiven = false;
            _feraTime = 0f;
            _runTime = 0f;
            _embaloArmed = false;
            _embaloTime = 0f;
            _burnTarget = null;
            _burnTime = 0f;
            _returnTarget = null;
            _returnTime = 0f;
            _lenhadorStacks = 0;
            _lenhadorTime = 0f;
            _lancaArmed = false;
            _passoTime = 0f;
            _miraArmed = false;
            _olwenCount = 0;
            _olwenTime = 0f;
            _nimResets = 0;
            _nimRecastsPending = 0;
            _nimHalfJump = false;
            _nimPendingTime = 0f;
            _nimCharges = 0f;
            _runeTarget = null;
            _runeCount = 0;
            _runeTime = 0f;
        }

        // ---------- Antes do golpe ----------

        private float OwnOutgoing(Damageable target, ref DamageRequest request)
        {
            if (request.Kind == DamageKind.Bleed || target == null) return 0f;
            float bonus = 0f;
            bool basic = request.Kind == DamageKind.BasicAttack;
            int slot = request.AbilitySlot;
            float distance = Combat.FlatDistance(_owner.transform.position, target.transform.position);

            // Ulla, Peso na Ponta.
            if (basic && _pesoWindow > 0f)
            {
                bonus += PassiveRules.Ulla.PesoBonus;
                request.ExtraBleed += PassiveRules.Ulla.PesoBleed;
                _pesoWindow = 0f;
                StartCooldown(PesoNaPonta, PassiveRules.Ulla.PesoCooldown);
            }

            // Hask, Ressonância: dano fixo no próximo básico no alvo marcado.
            if (basic && _resTime > 0f && target == _resTarget)
            {
                request.Amount += Scaled(PassiveRules.Hask.RessonanciaBase, PassiveRules.Hask.RessonanciaRatio, "Damage");
                _resTime = 0f;
                _resTarget = null;
                StartCooldown(Ressonancia, PassiveRules.Hask.RessonanciaCooldown);
            }

            // Iska, Arremesso Medido.
            if ((basic || slot == Slot1) && Ready(ArremessoMedido) && distance >= PassiveRules.Iska.MedidoMinDistance)
            {
                bonus += PassiveRules.Iska.MedidoBonus;
                StartCooldown(ArremessoMedido, PassiveRules.Iska.MedidoCooldown);
            }

            // Tavi, Toxina: 3º básico seguido no mesmo alvo.
            if (basic && Has(Toxina))
            {
                _taviCount = PassiveRules.NextStreak(_taviCount, target == _taviTarget);
                _taviTarget = target;
                if (_taviCount >= PassiveRules.Tavi.ToxinaHits && Ready(Toxina))
                {
                    request.ExtraBleed += PassiveRules.Tavi.ToxinaBleed;
                    target.Status.AddAntiHeal(PassiveRules.Tavi.ToxinaAntiHeal, PassiveRules.Tavi.ToxinaAntiHealSeconds);
                    _taviCount = 0;
                    StartCooldown(Toxina, PassiveRules.Tavi.ToxinaCooldown);
                }
            }

            // Seln, Sem Rosto, Sem Pressa.
            if (basic && _selnCritReady)
            {
                request.ForceCrit = true;
                _selnCritReady = false;
                StartCooldown(SemRosto, PassiveRules.Seln.SemRostoCooldown);
            }

            // Kaela, Olho de Falcão.
            if (_falconTime > 0f && distance >= PassiveRules.Kaela.FalcaoMinDistance) bonus += PassiveRules.Kaela.FalcaoBonus;

            // Dorrin, Cano Curto.
            if (basic && Ready(CanoCurto) && distance <= PassiveRules.Dorrin.CanoMaxDistance)
            {
                bonus += PassiveRules.Dorrin.CanoBonus;
                if (target is Champion pushed)
                {
                    Vector3 away = target.transform.position - _owner.transform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.0001f) pushed.Push(away.normalized * PassiveRules.Dorrin.CanoPush);
                }
                StartCooldown(CanoCurto, PassiveRules.Dorrin.CanoCooldown);
            }

            // Vellum, Tinta Fresca.
            if (_inkTime > 0f && target == _inkTarget) bonus += PassiveRules.Vellum.TintaBonus;

            // Ammon, Embalo: o primeiro golpe depois de correr.
            if (_embaloArmed)
            {
                bonus += PassiveRules.Ammon.EmbaloBonus;
                EndEmbalo();
            }

            // Hrolda, Runa Viva.
            if (basic && _burnTime > 0f && target == _burnTarget && Ready(RunaViva))
            {
                bonus += PassiveRules.Hrolda.RunaBonus;
                StartCooldown(RunaViva, PassiveRules.Hrolda.RunaCooldown);
            }

            // Lusk, Lenhador.
            if (basic && _lenhadorStacks >= PassiveRules.Lusk.LenhadorMaxStacks)
            {
                bonus += PassiveRules.Lusk.LenhadorBonus;
                request.ExtraBleed += PassiveRules.Lusk.LenhadorBleed;
                _lenhadorStacks = 0;
                StartCooldown(Lenhador, PassiveRules.Lusk.LenhadorCooldown);
            }

            // Gruk, Atrás da Lança: o salto depois da lança.
            if (slot == Slot2 && _lancaArmed)
            {
                bonus += PassiveRules.Gruk.LancaBonus;
                _lancaArmed = false;
            }

            // Fenn, Mira Paciente.
            if ((basic || slot == Slot1) && _miraArmed)
            {
                bonus += PassiveRules.Fenn.MiraBonus;
                _miraArmed = false;
                StartCooldown(MiraPaciente, PassiveRules.Fenn.MiraCooldown);
            }

            // Thessa, Sangue Fervendo.
            if (Has(SangueFervendo))
                bonus += PassiveRules.Thessa.FervendoBonus(_owner.Health / Mathf.Max(1f, _owner.MaxHealth));

            // Olwen, Três Golpes.
            if (basic && Has(TresGolpes))
            {
                _olwenCount = Mathf.Min(PassiveRules.Olwen.TresGolpesHits, _olwenCount + 1);
                _olwenTime = PassiveRules.Olwen.TresGolpesReset;
                if (_olwenCount >= PassiveRules.Olwen.TresGolpesHits && Ready(TresGolpes))
                {
                    bonus += PassiveRules.Olwen.TresGolpesBonus;
                    _olwenCount = 0;
                    StartCooldown(TresGolpes, PassiveRules.Olwen.TresGolpesCooldown);
                }
            }

            // Nim, Salto Inquieto: os saltos de volta causam metade do dano.
            if (slot == Slot1 && _nimHalfJump) bonus -= PassiveRules.Nim.InquietoRecastPenalty;

            // Nim, Rastro Elétrico.
            if (basic && _nimCharges >= 1f && Ready(RastroEletrico))
            {
                bonus += PassiveRules.Nim.RastroBonus(_nimCharges);
                _nimCharges = 0f;
                StartCooldown(RastroEletrico, PassiveRules.Nim.RastroCooldown);
            }

            return bonus;
        }

        // ---------- Depois do golpe ----------

        private void OwnDealt(Damageable target, float dealt, DamageRequest request)
        {
            if (target == null || request.Kind == DamageKind.Bleed) return;
            bool basic = request.Kind == DamageKind.BasicAttack;
            int slot = request.AbilitySlot;
            bool ability = slot >= 0;
            bool hero = target.IsHero;
            float distance = Combat.FlatDistance(_owner.transform.position, target.transform.position);

            // Gorvan, Metal Rubro: o 4º básico solta brasa em volta do alvo.
            if (basic && Has(MetalRubro))
            {
                _gorvanHits = Mathf.Min(PassiveRules.Gorvan.MetalRubroHits, _gorvanHits + 1);
                if (_gorvanHits >= PassiveRules.Gorvan.MetalRubroHits && Ready(MetalRubro))
                {
                    _gorvanHits = 0;
                    StartCooldown(MetalRubro, PassiveRules.Gorvan.MetalRubroCooldown);
                    Pulse(target.transform.position, PassiveRules.Gorvan.MetalRubroRadius,
                        Scaled(PassiveRules.Gorvan.MetalRubroBase, PassiveRules.Gorvan.MetalRubroRatio, "Damage"), DamageType.Physical,
                        PassiveRules.Gorvan.MetalRubroSlow, PassiveRules.Gorvan.MetalRubroSlowSeconds);
                }
            }

            // Ulla, Corrente de Guerra: cada inimigo da Varredura ou do Ciclone soma redução.
            if ((slot == Slot2 || slot == SlotSp) && Has(CorrenteDeGuerra))
            {
                if (_correnteWindow > 0f)
                {
                    _correnteStacks = Mathf.Min(PassiveRules.Ulla.CorrenteMaxStacks, _correnteStacks + 1);
                }
                else if (Ready(CorrenteDeGuerra))
                {
                    _correnteStacks = 1;
                    _correnteWindow = PassiveRules.Ulla.CorrenteWindow;
                    StartCooldown(CorrenteDeGuerra, PassiveRules.Ulla.CorrenteCooldown);
                }
                if (_correnteWindow > 0f)
                    _owner.Status.AddDamageReduction(CorrenteDeGuerra, PassiveRules.Ulla.CorrenteReduction(_correnteStacks), PassiveRules.Ulla.CorrenteSeconds);
            }

            // Kesh, Sem Descanso.
            if (basic && hero && Has(SemDescanso))
            {
                _keshStacks = Mathf.Min(PassiveRules.Kesh.SemDescansoMaxStacks, _keshStacks + 1);
                _keshTime = PassiveRules.Kesh.SemDescansoReset;
                _owner.Status.AddAttackSpeedBonus(SemDescanso, PassiveRules.Kesh.AttackSpeed(_keshStacks), PassiveRules.Kesh.SemDescansoReset);
            }

            // Hask, Ressonância: marca quem o salto ou o eco acertou.
            if ((slot == Slot1 || slot == Slot2) && Ready(Ressonancia))
            {
                _resTarget = target;
                _resTime = PassiveRules.Hask.RessonanciaSeconds;
            }

            // Seln, Sem Rosto: acertos seguidos no mesmo campeão.
            if (hero && Has(SemRosto))
            {
                _selnCount = PassiveRules.NextStreak(_selnCount, target == _selnTarget);
                _selnTarget = target;
                if (_selnCount >= PassiveRules.Seln.SemRostoHits && Ready(SemRosto) && !_selnCritReady)
                {
                    _selnCritReady = true;
                    _selnCount = 0;
                }
            }

            // Kaela, Olho de Falcão e Alvo Parado.
            if (distance >= PassiveRules.Kaela.FalcaoMinDistance && Ready(OlhoDeFalcao))
            {
                _falconTime = PassiveRules.Kaela.FalcaoSeconds;
                StartCooldown(OlhoDeFalcao, PassiveRules.Kaela.FalcaoCooldown);
            }
            if (Ready(AlvoParado) && IsHeldInPlace(target))
            {
                CutCooldown(Slot2, PassiveRules.Kaela.ParadoCooldownCut);
                StartCooldown(AlvoParado, PassiveRules.Kaela.ParadoCooldown);
            }

            // Maelis, Frio que Prende (a lentidão desta habilidade entra depois do golpe: conta só a que já havia).
            if (ability && Ready(FrioQuePrende) && target.Status.Slow > 0f)
            {
                target.Status.AddRoot(PassiveRules.Maelis.FrioRootSeconds);
                StartCooldown(FrioQuePrende, PassiveRules.Maelis.FrioCooldown);
            }

            // Oduya, Raio Saltitante.
            if (basic && Has(RaioSaltitante))
            {
                _oduyaHits = Mathf.Min(PassiveRules.Oduya.SaltoHits, _oduyaHits + 1);
                if (_oduyaHits >= PassiveRules.Oduya.SaltoHits && Ready(RaioSaltitante))
                {
                    var next = OtherEnemyNear(target, PassiveRules.Oduya.SaltoRadius);
                    if (next != null)
                    {
                        _oduyaHits = 0;
                        StartCooldown(RaioSaltitante, PassiveRules.Oduya.SaltoCooldown);
                        if (_owner.VisibleToLocal)
                            Vfx.Beam(target.transform.position + Vector3.up, next.transform.position + Vector3.up, _owner.BasicStyle);
                        PassiveHit(next, _owner.BasicDamage * PassiveRules.Oduya.SaltoDamageFraction, _owner.BasicType);
                    }
                }
            }

            // Vellum, Tinta Fresca: runa que acerta marca o alvo.
            if ((slot == Slot1 || slot == SlotSp) && Ready(TintaFresca))
            {
                _inkTarget = target;
                _inkTime = PassiveRules.Vellum.TintaSeconds;
                StartCooldown(TintaFresca, PassiveRules.Vellum.TintaCooldown);
            }

            // Merra, Seiva Viva.
            if (ability && Ready(SeivaViva) && (target.Status.Slow > 0f || target.Status.Rooted))
            {
                _owner.Heal(_owner.MaxHealth * PassiveRules.Merra.SeivaHeal);
                StartCooldown(SeivaViva, PassiveRules.Merra.SeivaCooldown);
            }

            // Auren, Luz que Revela.
            if ((slot == Slot1 || slot == Slot2) && target is Champion revealed && Ready(LuzQueRevela))
            {
                revealed.RevealFor(PassiveRules.Auren.RevelaSeconds);
                StartCooldown(LuzQueRevela, PassiveRules.Auren.RevelaCooldown);
            }

            // Kaarn, Faro de Sangue e Fera Acuada.
            if (hero && Ready(FaroDeSangue) && target.Health < target.MaxHealth * PassiveRules.Kaarn.FaroHealthFraction)
            {
                CutCooldown(Slot1, PassiveRules.Kaarn.FaroCooldownCut);
                _owner.Status.AddDamageBonus(FaroDeSangue, PassiveRules.Kaarn.FaroBonus, PassiveRules.Kaarn.FaroSeconds);
                StartCooldown(FaroDeSangue, PassiveRules.Kaarn.FaroCooldown);
            }
            if (basic && _feraTime > 0f) _owner.Heal(dealt * PassiveRules.Kaarn.FeraLifesteal);

            // Ammon, Couro de Bronze.
            if ((slot == Slot1 || slot == SlotSp) && Ready(CouroDeBronze))
            {
                _owner.Status.AddDamageReduction(CouroDeBronze, PassiveRules.Ammon.CouroReduction, PassiveRules.Ammon.CouroSeconds);
                StartCooldown(CouroDeBronze, PassiveRules.Ammon.CouroCooldown);
            }

            // Hrolda, Runa Viva: quem a Runa de Brasa queimou.
            if (slot == Slot2 && Has(RunaViva))
            {
                _burnTarget = target;
                _burnTime = PassiveRules.Hrolda.RunaMarkSeconds;
            }

            // Lusk, Volta da Machadinha e Lenhador.
            if (slot == Slot1 && Ready(VoltaDaMachadinha))
            {
                _returnTarget = target;
                _returnTime = PassiveRules.Lusk.VoltaDelay;
                _returnAmount = request.Amount * PassiveRules.Lusk.VoltaDamageFraction;
                _returnType = request.Type;
                StartCooldown(VoltaDaMachadinha, PassiveRules.Lusk.VoltaCooldown);
            }
            if ((basic || ability) && Ready(Lenhador))
            {
                _lenhadorStacks = Mathf.Min(PassiveRules.Lusk.LenhadorMaxStacks, _lenhadorStacks + 1);
                _lenhadorTime = PassiveRules.Lusk.LenhadorReset;
            }

            // Gruk, Atrás da Lança.
            if (slot == Slot1 && Ready(AtrasDaLanca))
            {
                CutCooldown(Slot2, PassiveRules.Gruk.LancaCooldownCut);
                _lancaArmed = true;
                StartCooldown(AtrasDaLanca, PassiveRules.Gruk.LancaCooldown);
            }

            // Zerith, Brilho Remanescente: Explosão Estelar logo depois do Passo Estelar.
            if (slot == Slot2 && _passoTime > 0f && Ready(BrilhoRemanescente))
            {
                target.Status.AddSlow(PassiveRules.Zerith.BrilhoSlow, PassiveRules.Zerith.BrilhoSlowSeconds);
                CutCooldown(Slot1, PassiveRules.Zerith.BrilhoCooldownCut);
                _passoTime = 0f;
                StartCooldown(BrilhoRemanescente, PassiveRules.Zerith.BrilhoCooldown);
            }

            // Thessa, Transfusão.
            if (slot == Slot1 && hero && Ready(Transfusao))
            {
                _owner.Heal(_owner.MaxHealth * PassiveRules.Thessa.TransfusaoHeal);
                StartCooldown(Transfusao, PassiveRules.Thessa.TransfusaoCooldown);
            }

            // Ilsa, Runa Gravada: a 3ª runa no mesmo alvo explode.
            if (basic && Has(RunaGravada))
            {
                _runeCount = PassiveRules.NextStreak(_runeCount, target == _runeTarget);
                _runeTarget = target;
                _runeTime = PassiveRules.Ilsa.RunaReset;
                if (_runeCount >= PassiveRules.Ilsa.RunaHits && Ready(RunaGravada))
                {
                    _runeCount = 0;
                    StartCooldown(RunaGravada, PassiveRules.Ilsa.RunaCooldown);
                    Impact(target.transform.position, 1f);
                    PassiveHit(target, Scaled(PassiveRules.Ilsa.RunaBase, PassiveRules.Ilsa.RunaRatio, "MagicPower"), DamageType.Magic);
                }
            }
        }

        // ---------- Habilidades ----------

        private void OwnCast(int slot)
        {
            // Ulla, Peso na Ponta: qualquer habilidade arma o próximo básico.
            if (Ready(PesoNaPonta)) _pesoWindow = PassiveRules.Ulla.PesoWindow;

            // Hask, Corpo de Bronze: entrar saltando.
            if ((slot == Slot1 || slot == SlotSp) && Ready(CorpoDeBronze))
            {
                _owner.Status.AddDamageReduction(CorpoDeBronze, PassiveRules.Hask.BronzeReduction, PassiveRules.Hask.BronzeSeconds);
                StartCooldown(CorpoDeBronze, PassiveRules.Hask.BronzeCooldown);
            }

            // Iska, Mensageira.
            if (slot == Slot2 && Ready(Mensageira))
            {
                _owner.Status.AddSpeedBonus(Mensageira, PassiveRules.Iska.MensageiraSpeed, PassiveRules.Iska.MensageiraSeconds);
                StartCooldown(Mensageira, PassiveRules.Iska.MensageiraCooldown);
            }

            // Hrolda, Parede Rubra.
            if (slot == Slot1 && Ready(ParedeRubra))
            {
                _owner.AddShield(_owner.MaxHealth * PassiveRules.Hrolda.ParedeShield, PassiveRules.Hrolda.ParedeSeconds);
                StartCooldown(ParedeRubra, PassiveRules.Hrolda.ParedeCooldown);
            }

            // Taddeo, Guarda-Costas: escudo no aliado mais perto, ou nele mesmo.
            if (slot == Slot1 && Ready(GuardaCostas))
            {
                Champion protectedOne = NearestAlly(PassiveRules.Taddeo.GuardaRadius);
                if (protectedOne == null) protectedOne = _owner;
                protectedOne.AddShield(_owner.MaxHealth * PassiveRules.Taddeo.GuardaShield, PassiveRules.Taddeo.GuardaSeconds);
                StartCooldown(GuardaCostas, PassiveRules.Taddeo.GuardaCooldown);
            }

            // Nim, Salto Inquieto: este salto é de volta (vale metade do dano)?
            if (slot == Slot1 && Has(SaltoInquieto))
            {
                _nimHalfJump = _nimRecastsPending > 0;
                if (_nimHalfJump) _nimRecastsPending--;
            }

            // Zerith: o Passo Estelar abre a janela do Brilho; surgir dá redução.
            if (slot == Slot1 && Ready(BrilhoRemanescente)) _passoTime = PassiveRules.Zerith.BrilhoWindow;
            if ((slot == Slot1 || slot == SlotSp) && Ready(EntreEstrelas))
            {
                _owner.Status.AddDamageReduction(EntreEstrelas, PassiveRules.Zerith.EstrelasReduction, PassiveRules.Zerith.EstrelasSeconds);
                StartCooldown(EntreEstrelas, PassiveRules.Zerith.EstrelasCooldown);
            }
        }

        private void OwnResolved(int slot, bool hit)
        {
            bool normal = slot == Slot1 || slot == Slot2;

            // Auren, Chama Constante.
            if (normal && hit && Ready(ChamaConstante))
            {
                _owner.Heal(_owner.MaxHealth * PassiveRules.Auren.ChamaHeal);
                StartCooldown(ChamaConstante, PassiveRules.Auren.ChamaCooldown);
            }

            // Fenn, Silenciador: some ao terminar o Passo nas Sombras (o golpe da investida não revela).
            if (slot == Slot2 && Ready(Silenciador))
            {
                _owner.Status.SetInvisible(PassiveRules.Fenn.SilenciadorSeconds);
                StartCooldown(Silenciador, PassiveRules.Fenn.SilenciadorCooldown);
            }

            // Olwen, Mente Calma.
            if (normal && hit && Ready(MenteCalma))
            {
                _owner.Status.AddAttackSpeedBonus(MenteCalma, PassiveRules.Olwen.MenteAttackSpeed, PassiveRules.Olwen.MenteSeconds);
                StartCooldown(MenteCalma, PassiveRules.Olwen.MenteCooldown);
            }

            // Nim, Salto Inquieto: o salto que acerta volta rápido, até 2 vezes; errar encerra a sequência.
            if (slot == Slot1 && Ready(SaltoInquieto))
            {
                if (hit)
                {
                    _owner.CooldownLeft[Slot1] = Mathf.Min(_owner.CooldownLeft[Slot1], PassiveRules.Nim.InquietoRecast);
                    _nimResets++;
                    _nimRecastsPending++;
                    _nimPendingTime = PassiveRules.Nim.InquietoRecast + PassiveRules.Nim.InquietoRecastWindow;
                    if (_nimResets >= PassiveRules.Nim.InquietoMaxResets) EndNimChain();
                }
                else if (_nimResets > 0)
                {
                    EndNimChain();
                }
            }
        }

        // ---------- Dano recebido ----------

        private void OwnTookDamage(DamageInfo info, float hpFraction)
        {
            var source = info.Source;
            bool basicHit = info.Kind == DamageKind.BasicAttack && source != null;
            float sourceDistance = basicHit ? Combat.FlatDistance(source.transform.position, _owner.transform.position) : float.MaxValue;

            // Vellum, Pergaminho de Proteção: qualquer dano recomeça a contagem.
            _quietTime = 0f;
            _scrollGiven = false;

            // Gorvan, Avental de Forja.
            if ((info.Kind == DamageKind.Ability || info.Kind == DamageKind.Special) && source != null && source.IsHero &&
                Ready(AventalDeForja))
            {
                _owner.AddShield(_owner.MaxHealth * PassiveRules.Gorvan.AventalShield, PassiveRules.Gorvan.AventalSeconds);
                StartCooldown(AventalDeForja, PassiveRules.Gorvan.AventalCooldown);
            }

            // Tavi, Pele de Víbora.
            if (Ready(PeleDeVibora) && hpFraction < PassiveRules.Tavi.ViboraHealthFraction)
            {
                _owner.Status.SetInvisible(PassiveRules.Tavi.ViboraInvisibleSeconds);
                _owner.Status.AddSpeedBonus(PeleDeVibora, PassiveRules.Tavi.ViboraSpeed, PassiveRules.Tavi.ViboraInvisibleSeconds);
                StartCooldown(PeleDeVibora, PassiveRules.Tavi.ViboraCooldown);
            }

            // Dorrin, Pólvora de Reserva.
            if (Ready(PolvoraDeReserva) && hpFraction < PassiveRules.Dorrin.ReservaHealthFraction)
            {
                _owner.CooldownLeft[Slot1] *= 1f - PassiveRules.Dorrin.ReservaCooldownCut;
                _owner.Status.AddSpeedBonus(PolvoraDeReserva, PassiveRules.Dorrin.ReservaSpeed, PassiveRules.Dorrin.ReservaSeconds);
                StartCooldown(PolvoraDeReserva, PassiveRules.Dorrin.ReservaCooldown);
            }

            // Maelis, Véu de Bruma.
            if (sourceDistance <= PassiveRules.Maelis.VeuMaxDistance && Ready(VeuDeBruma))
            {
                _owner.AddShield(_owner.MaxHealth * PassiveRules.Maelis.VeuShield, PassiveRules.Maelis.VeuSeconds);
                StartCooldown(VeuDeBruma, PassiveRules.Maelis.VeuCooldown);
            }

            // Oduya, Para-raios.
            if (Ready(ParaRaios) && hpFraction < PassiveRules.Oduya.ParaRaiosHealthFraction)
            {
                StartCooldown(ParaRaios, PassiveRules.Oduya.ParaRaiosCooldown);
                Pulse(_owner.transform.position, PassiveRules.Oduya.ParaRaiosRadius,
                    Scaled(PassiveRules.Oduya.ParaRaiosBase, PassiveRules.Oduya.ParaRaiosRatio, "MagicPower"), DamageType.Magic,
                    PassiveRules.Oduya.ParaRaiosSlow, PassiveRules.Oduya.ParaRaiosSlowSeconds);
            }

            // Merra, Espinhos de Defesa: devolve em quem bateu de perto.
            if (sourceDistance <= PassiveRules.Merra.EspinhosMaxDistance && source.Team != _owner.Team && Ready(EspinhosDeDefesa))
            {
                StartCooldown(EspinhosDeDefesa, PassiveRules.Merra.EspinhosCooldown);
                PassiveHit(source, Scaled(PassiveRules.Merra.EspinhosBase, PassiveRules.Merra.EspinhosRatio, "MagicPower"), DamageType.Magic);
                source.Status.AddSlow(PassiveRules.Merra.EspinhosSlow, PassiveRules.Merra.EspinhosSlowSeconds);
            }

            // Kaarn, Fera Acuada.
            if (Ready(FeraAcuada) && hpFraction < PassiveRules.Kaarn.FeraHealthFraction)
            {
                _feraTime = PassiveRules.Kaarn.FeraSeconds;
                StartCooldown(FeraAcuada, PassiveRules.Kaarn.FeraCooldown);
            }

            // Taddeo, Escudo Partido.
            if (Ready(EscudoPartido) && hpFraction < PassiveRules.Taddeo.PartidoHealthFraction)
            {
                _owner.Status.AddDamageReduction(EscudoPartido, PassiveRules.Taddeo.PartidoSelfReduction, PassiveRules.Taddeo.PartidoSeconds);
                Combat.AlliesInRadius(_owner.transform.position, PassiveRules.Taddeo.PartidoAllyRadius, _owner.Team, _allies);
                for (int i = 0; i < _allies.Count; i++)
                    if (_allies[i] != _owner)
                        _allies[i].Status.AddDamageReduction(EscudoPartido, PassiveRules.Taddeo.PartidoAllyReduction, PassiveRules.Taddeo.PartidoSeconds);
                StartCooldown(EscudoPartido, PassiveRules.Taddeo.PartidoCooldown);
            }

            // Ilsa, Distância Segura.
            if (sourceDistance <= PassiveRules.Ilsa.DistanciaMaxDistance && Ready(DistanciaSegura))
            {
                _owner.Status.AddSpeedBonus(DistanciaSegura, PassiveRules.Ilsa.DistanciaSpeed, PassiveRules.Ilsa.DistanciaSeconds);
                StartCooldown(DistanciaSegura, PassiveRules.Ilsa.DistanciaCooldown);
            }
        }

        // ---------- Abates ----------

        private void OwnKill(bool assist)
        {
            // Kesh, Segundo Fôlego.
            if (Ready(SegundoFolego))
            {
                CutCooldown(Slot1, PassiveRules.Kesh.FolegoCooldownCut);
                CutCooldown(Slot2, PassiveRules.Kesh.FolegoCooldownCut);
                _owner.Status.AddSpeedBonus(SegundoFolego, PassiveRules.Kesh.FolegoSpeed, PassiveRules.Kesh.FolegoSeconds);
                StartCooldown(SegundoFolego, PassiveRules.Kesh.FolegoCooldown);
            }

            // Seln, Sentença Cumprida (só no abate).
            if (!assist && Ready(SentencaCumprida))
            {
                _owner.CooldownLeft[Slot1] = 0f;
                _owner.Status.SetInvisible(PassiveRules.Seln.SentencaInvisibleSeconds);
                StartCooldown(SentencaCumprida, PassiveRules.Seln.SentencaCooldown);
            }

            // Gruk, Fúria da Tempestade.
            if (Ready(FuriaDaTempestade))
            {
                _owner.Status.AddAttackSpeedBonus(FuriaDaTempestade, PassiveRules.Gruk.FuriaAttackSpeed, PassiveRules.Gruk.FuriaSeconds);
                _owner.Status.AddDamageBonus(FuriaDaTempestade, PassiveRules.Gruk.FuriaBonus, PassiveRules.Gruk.FuriaSeconds);
                StartCooldown(FuriaDaTempestade, PassiveRules.Gruk.FuriaCooldown);
            }
        }

        // ---------- Ajudantes ----------

        /// <summary>Dano de passiva: base × nível + proporção do Dano ou do PM dos itens.</summary>
        private float Scaled(float baseValue, float ratio, string scalesWith)
        {
            var stats = _owner.Stats;
            float scaling = AbilityDamage.ScalingStat(scalesWith, stats.Get(StatType.Damage), stats.Get(StatType.MagicPower));
            return AbilityDamage.Compute(baseValue, ratio, scaling, _owner.Level, 0f);
        }

        /// <summary>Golpe de passiva: conta como habilidade sem botão (não crita e não arma passivas de habilidade).</summary>
        private void PassiveHit(Damageable target, float amount, DamageType type)
        {
            if (target == null || target.IsDead || amount <= 0f) return;
            Combat.Hit(_owner, target, DamageRequest.Create(amount, type, DamageKind.Ability));
        }

        private void Pulse(Vector3 center, float radius, float amount, DamageType type, float slow, float slowSeconds)
        {
            Combat.EnemiesInRadius(center, radius, _owner.Team, _enemies);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var enemy = _enemies[i];
                PassiveHit(enemy, amount, type);
                if (slow > 0f && !enemy.IsDead) enemy.Status.AddSlow(slow, slowSeconds);
            }
            Impact(center, radius);
        }

        private void Impact(Vector3 point, float radius)
        {
            if (_owner.VisibleToLocal) Vfx.Impact(point, _owner.BasicStyle, radius);
        }

        private Damageable OtherEnemyNear(Damageable around, float radius)
        {
            Combat.EnemiesInRadius(around.transform.position, radius, _owner.Team, _enemies);
            Damageable best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == around || e.IsDead) continue;
                float d = (e.transform.position - around.transform.position).sqrMagnitude;
                if (d < bestDist) { best = e; bestDist = d; }
            }
            return best;
        }

        private Champion NearestAlly(float radius)
        {
            Combat.AlliesInRadius(_owner.transform.position, radius, _owner.Team, _allies);
            Champion best = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _allies.Count; i++)
            {
                var a = _allies[i];
                if (a == _owner) continue;
                float d = (a.transform.position - _owner.transform.position).sqrMagnitude;
                if (d < bestDist) { best = a; bestDist = d; }
            }
            return best;
        }

        /// <summary>Alvo que não está saindo do lugar: lento, preso, atordoado ou campeão parado.</summary>
        private static bool IsHeldInPlace(Damageable target)
        {
            if (target.Status.Slow > 0f || target.Status.Rooted) return true;
            return target is Champion c && c.StillTime >= PassiveRules.Kaela.ParadoStillSeconds;
        }

        private void CutCooldown(int slot, float seconds)
        {
            _owner.CooldownLeft[slot] = Mathf.Max(0f, _owner.CooldownLeft[slot] - seconds);
        }

        private void EndEmbalo()
        {
            _embaloArmed = false;
            _runTime = 0f;
            _owner.Status.AddSpeedBonus(Embalo, 0f, 0f);
            StartCooldown(Embalo, PassiveRules.Ammon.EmbaloCooldown);
        }

        private void EndNimChain()
        {
            _nimResets = 0;
            StartCooldown(SaltoInquieto, PassiveRules.Nim.InquietoCooldown);
        }
    }
}
