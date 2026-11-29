using System.Collections.Generic;

namespace CacaAoFantasma.Core.GhostHunt
{
    /// <summary>Destinatário candidato, como o host o vê.</summary>
    public readonly struct RecipientInfo
    {
        public readonly byte PlayerId;
        public readonly bool Alive;
        public readonly bool Connected;
        public readonly bool IsImpostor;
        public RecipientInfo(byte id, bool alive, bool connected, bool isImpostor)
        { PlayerId = id; Alive = alive; Connected = connected; IsImpostor = isImpostor; }

        /// <summary>FALAR só pode ir para tripulante vivo e conectado.</summary>
        public bool Valid => Alive && Connected && !IsImpostor;
    }

    public sealed class SpiritMessageResult
    {
        public GhostReject Reject = GhostReject.None;
        public bool Accepted => Reject == GhostReject.None;
        /// <summary>Texto que será entregue (já censurado, se for o caso).</summary>
        public string FinalText = "";
        /// <summary>Quantos impostores DIFERENTES a mensagem citava.</summary>
        public int ImpostorsNamed;
        /// <summary>true = citou 2+ impostores: nomes viraram "*" e as habilidades do fantasma ficam bloqueadas para sempre.</summary>
        public bool Censored;
        public bool BlockAbilities => Censored;
    }

    /// <summary>
    /// Regras da mensagem espiritual (FALAR), aplicadas NO HOST:
    ///  - 1 envio por partida por fantasma (checado em GhostHuntState.CheckAbility(Speak));
    ///  - só para tripulante vivo (nunca impostor);
    ///  - pode revelar no máximo 1 impostor; citando 2 ou mais, TODOS os nomes de impostores viram "*"
    ///    e as habilidades da função são bloqueadas permanentemente;
    ///  - nomes reconhecidos sem diferenciar maiúsculas/minúsculas, acentos e pontuação (NameMatcher);
    ///  - mensagem vazia, longa demais ou duplicada é recusada.
    /// Lógica pura: sem dependência do Unity/Among Us.
    /// </summary>
    public static class SpiritMessage
    {
        public const int MaxLength = 100;        // limite do chat do Among Us
        public const string CensorMark = "*";

        public static SpiritMessageResult Evaluate(string text, RecipientInfo recipient, IReadOnlyCollection<NamedPlayer> impostors,
                                                   GhostHuntState state = null, int maxLength = MaxLength)
        {
            var res = new SpiritMessageResult();
            string trimmed = (text ?? "").Trim();
            if (!recipient.Valid) { res.Reject = GhostReject.InvalidRecipient; return res; }
            if (NameMatcher.Canonical(trimmed).Length == 0) { res.Reject = GhostReject.EmptyMessage; return res; }
            if (trimmed.Length > maxLength) { res.Reject = GhostReject.MessageTooLong; return res; }

            var mentions = NameMatcher.Find(trimmed, impostors);
            var distinct = new HashSet<byte>();
            foreach (var m in mentions) distinct.Add(m.PlayerId);
            res.ImpostorsNamed = distinct.Count;

            if (distinct.Count >= 2)
            {
                res.Censored = true;
                res.FinalText = NameMatcher.Replace(trimmed, mentions, CensorMark);
            }
            else res.FinalText = trimmed;

            if (state != null && state.WasDelivered(recipient.PlayerId, res.FinalText)) { res.Reject = GhostReject.Duplicate; return res; }
            return res;
        }
    }
}
