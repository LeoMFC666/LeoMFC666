using System;
using System.Collections.Generic;

namespace CacaAoFantasma.Core.GhostHunt
{
    public enum GhostAbility : byte { Speak = 0, Flicker = 1, Sabotage = 2, Doors = 3, MarkBody = 4, Haunt = 5 }

    public enum GhostReject : byte
    {
        None = 0,
        NotGhostHunter = 1,
        NotDead = 2,
        Blocked = 3,
        OnCooldown = 4,
        GameNotRunning = 5,
        MeetingActive = 6,
        AlreadyUsed = 7,
        Duplicate = 8,
        InvalidRecipient = 9,
        EmptyMessage = 10,
        MessageTooLong = 11,
        NoTarget = 12,
        SabotageUnavailable = 13,
        SabotageActive = 14,
        SabotageCooldown = 15,
        GameRejected = 16,
        Disabled = 17,
        RecipientUnreachable = 18,
        DoorsCooldown = 19,
    }

    /// <summary>Texto mostrado ao fantasma para cada recusa (pt-BR).</summary>
    public static class GhostRejectText
    {
        public static string Of(GhostReject r)
        {
            switch (r)
            {
                case GhostReject.None: return "OK";
                case GhostReject.NotGhostHunter: return "Você não é o Caça ao Fantasma.";
                case GhostReject.NotDead: return "As habilidades só funcionam depois que você morrer.";
                case GhostReject.Blocked: return "Suas habilidades foram bloqueadas permanentemente.";
                case GhostReject.OnCooldown: return "Habilidade em recarga.";
                case GhostReject.GameNotRunning: return "A partida não está em andamento.";
                case GhostReject.MeetingActive: return "Indisponível durante reuniões.";
                case GhostReject.AlreadyUsed: return "Você já usou sua mensagem espiritual nesta partida.";
                case GhostReject.Duplicate: return "Mensagem duplicada ignorada.";
                case GhostReject.InvalidRecipient: return "Destinatário inválido (precisa ser um tripulante vivo).";
                case GhostReject.EmptyMessage: return "A mensagem está vazia.";
                case GhostReject.MessageTooLong: return "A mensagem é longa demais.";
                case GhostReject.NoTarget: return "Nada por perto para usar esta habilidade.";
                case GhostReject.SabotageUnavailable: return "Este mapa não tem essa sabotagem.";
                case GhostReject.SabotageActive: return "Já existe uma sabotagem ativa.";
                case GhostReject.SabotageCooldown: return "As sabotagens ainda estão em recarga.";
                case GhostReject.GameRejected: return "O jogo recusou a ação.";
                case GhostReject.Disabled: return "Esta habilidade está desativada nesta sala.";
                case GhostReject.RecipientUnreachable: return "Não foi possível entregar a mensagem a esse jogador.";
                case GhostReject.DoorsCooldown: return "As portas desta sala ainda estão em recarga.";
                default: return r.ToString();
            }
        }
    }

    /// <summary>Contexto da partida no momento da ação, lido do jogo pelo host.</summary>
    public readonly struct GhostContext
    {
        public readonly bool GameRunning;
        public readonly bool MeetingActive;
        public readonly bool SenderDead;
        public readonly double Now;
        public GhostContext(bool gameRunning, bool meetingActive, bool senderDead, double now)
        { GameRunning = gameRunning; MeetingActive = meetingActive; SenderDead = senderDead; Now = now; }
    }

    /// <summary>
    /// Estado AUTORITATIVO do Caça ao Fantasma, mantido só no host. Os clientes apenas pedem ações; quem decide é isto.
    /// Uma instância por partida (Reset ao começar/terminar). Lógica pura: sem dependência do Unity/Among Us.
    /// </summary>
    public sealed class GhostHuntState
    {
        public sealed class Record
        {
            public readonly byte PlayerId;
            public bool Blocked;
            public bool MessageUsed;
            public readonly Dictionary<GhostAbility, double> ReadyAt = new Dictionary<GhostAbility, double>();
            public readonly HashSet<uint> Nonces = new HashSet<uint>();
            public Record(byte id) { PlayerId = id; }
        }

        private readonly Dictionary<byte, Record> _ghosts = new Dictionary<byte, Record>();
        private readonly HashSet<string> _delivered = new HashSet<string>();

        public IReadOnlyCollection<byte> GhostHunters => _ghosts.Keys;

        public void Reset() { _ghosts.Clear(); _delivered.Clear(); }

        public void Assign(byte playerId) { if (!_ghosts.ContainsKey(playerId)) _ghosts[playerId] = new Record(playerId); }

        public bool IsGhostHunter(byte playerId) => _ghosts.ContainsKey(playerId);

        public Record Get(byte playerId) => _ghosts.TryGetValue(playerId, out var r) ? r : null;

        /// <summary>Regras comuns a TODAS as habilidades (inclui FALAR).</summary>
        public GhostReject CheckCommon(byte sender, GhostContext ctx)
        {
            var r = Get(sender);
            if (r == null) return GhostReject.NotGhostHunter;
            if (!ctx.GameRunning) return GhostReject.GameNotRunning;
            if (!ctx.SenderDead) return GhostReject.NotDead;
            if (r.Blocked) return GhostReject.Blocked;
            if (ctx.MeetingActive) return GhostReject.MeetingActive;
            return GhostReject.None;
        }

        public GhostReject CheckAbility(byte sender, GhostAbility ability, GhostContext ctx)
        {
            var common = CheckCommon(sender, ctx);
            if (common != GhostReject.None) return common;
            var r = Get(sender);
            if (ability == GhostAbility.Speak && r.MessageUsed) return GhostReject.AlreadyUsed;
            if (r.ReadyAt.TryGetValue(ability, out var at) && ctx.Now < at) return GhostReject.OnCooldown;
            return GhostReject.None;
        }

        /// <summary>Segundos restantes de recarga (0 = pronta).</summary>
        public double Remaining(byte sender, GhostAbility ability, double now)
        {
            var r = Get(sender);
            if (r == null || !r.ReadyAt.TryGetValue(ability, out var at)) return 0;
            return Math.Max(0, at - now);
        }

        public void Consume(byte sender, GhostAbility ability, double now, double cooldownSeconds)
        {
            var r = Get(sender);
            if (r == null) return;
            r.ReadyAt[ability] = now + Math.Max(0, cooldownSeconds);
            if (ability == GhostAbility.Speak) r.MessageUsed = true;
        }

        /// <summary>Retorna false se este nonce já foi visto para este fantasma (pedido repetido).</summary>
        public bool RegisterNonce(byte sender, uint nonce)
        {
            var r = Get(sender);
            return r != null && r.Nonces.Add(nonce);
        }

        public void Block(byte sender) { var r = Get(sender); if (r != null) r.Blocked = true; }

        /// <summary>Retorna false se a MESMA mensagem (forma canônica) já foi entregue a este destinatário.</summary>
        public bool RegisterDelivery(byte recipient, string text)
        {
            return _delivered.Add(recipient + "|" + NameMatcher.Canonical(text));
        }

        public bool WasDelivered(byte recipient, string text) => _delivered.Contains(recipient + "|" + NameMatcher.Canonical(text));
    }
}
