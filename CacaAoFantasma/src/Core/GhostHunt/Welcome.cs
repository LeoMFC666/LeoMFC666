using System;
using System.Collections.Generic;

namespace CacaAoFantasma.Core.GhostHunt
{
    /// <summary>
    /// Mensagem de boas-vindas sem duplicar:
    ///  - cada cliente com o mod mostra para si mesmo UMA vez por sala (inclusive o host ao criar a sala);
    ///  - o host envia pelo chat, só para quem entrou SEM o mod (detectado pela falta do handshake), uma vez por jogador;
    ///  - se a mesma frase chegar de novo pelo chat num cliente que já a mostrou, é descartada.
    /// Lógica pura: sem dependência do Unity/Among Us.
    /// </summary>
    public sealed class WelcomeTracker
    {
        public const string Text = "OLÁ, SEJA BEM VINDO A ESSE MOD, APROVEITE, CRIADO POR ZAPZYN";

        private string _room;
        private bool _localShown;
        private readonly Dictionary<int, double> _joinedAt = new Dictionary<int, double>();
        private readonly HashSet<int> _greeted = new HashSet<int>();

        public string Room => _room;
        public bool LocalShown => _localShown;

        /// <summary>Chamar ao criar/entrar numa sala. Trocar de sala zera tudo.</summary>
        public void EnterRoom(string room)
        {
            if (room == _room) return;
            _room = room;
            _localShown = false;
            _joinedAt.Clear();
            _greeted.Clear();
        }

        public void LeaveRoom() => EnterRoom(null);

        /// <summary>true só na primeira vez por sala.</summary>
        public bool TryShowLocal()
        {
            if (_room == null || _localShown) return false;
            _localShown = true;
            return true;
        }

        public void OnPlayerJoined(int clientId, double now)
        {
            if (_room == null || _greeted.Contains(clientId)) return;
            if (!_joinedAt.ContainsKey(clientId)) _joinedAt[clientId] = now;
        }

        public void OnPlayerLeft(int clientId) { _joinedAt.Remove(clientId); _greeted.Remove(clientId); }

        /// <summary>
        /// Clientes que o host deve cumprimentar AGORA pelo chat: entraram há pelo menos <paramref name="delay"/> segundos
        /// (tempo para o handshake chegar e o personagem aparecer), não têm o mod e ainda não foram cumprimentados.
        /// Quem tem o mod é marcado como cumprimentado sem envio (ele mostra sozinho).
        /// </summary>
        public List<int> DueGreetings(double now, double delay, Func<int, bool> isModded, Func<int, bool> isReady)
        {
            var due = new List<int>();
            foreach (var kv in _joinedAt)
            {
                if (_greeted.Contains(kv.Key) || now - kv.Value < delay || !isReady(kv.Key)) continue;
                if (!isModded(kv.Key)) due.Add(kv.Key);
                _greeted.Add(kv.Key);
            }
            foreach (var id in _greeted) _joinedAt.Remove(id);
            return due;
        }

        /// <summary>true = descartar esta mensagem de chat recebida (boas-vindas repetida).</summary>
        public bool IsDuplicateIncoming(string chatText)
        {
            if (!string.Equals((chatText ?? "").Trim(), Text, StringComparison.Ordinal)) return false;
            if (_localShown) return true;
            _localShown = true;
            return false;
        }
    }

    /// <summary>
    /// Identidade do criador (ZAPZYN). Preferência: friend code configurado (não dá para falsificar sem a conta);
    /// sem friend code configurado, usa o nome do jogador, ignorando maiúsculas/pontuação.
    /// Só adiciona uma etiqueta ao nome; não muda roupa, cor nem acessórios de ninguém.
    /// </summary>
    public static class CreatorIdentity
    {
        public const string CreatorName = "ZAPZYN";
        public const string Tag = "<size=65%><color=#B57CFF>CRIADOR DO MOD</color></size>";

        public static bool IsCreator(string playerName, string friendCode, string configuredFriendCode)
        {
            if (!string.IsNullOrWhiteSpace(configuredFriendCode))
                return !string.IsNullOrEmpty(friendCode)
                       && string.Equals(friendCode.Trim(), configuredFriendCode.Trim(), StringComparison.OrdinalIgnoreCase);
            return NameMatcher.Compact(playerName) == NameMatcher.Compact(CreatorName);
        }

        /// <summary>Texto do nome com a etiqueta em uma 2ª linha (idempotente).</summary>
        public static string WithTag(string nameText)
        {
            nameText = nameText ?? "";
            return nameText.Contains(Tag) ? nameText : nameText + "\n" + Tag;
        }
    }
}
