# CAÇA AO FANTASMA 👻 — criado por ZAPZYN

Mod **independente** para Among Us: `CacaAoFantasma.dll` v1.1.0 (plugin BepInEx IL2CPP, id `dev.zapzyn.cacaaofantasma`).
Não depende de nenhum outro mod e não inclui nenhum outro mod. Alvo: **FusionCore (Android) 0.045**.

## Aba "Caça ao Fantasma" (v1.1.0)
Na sala de espera: **Definições do Jogo → Definições das Funções**, a última aba (ícone de fantasma, roxa).
Feita com os mesmos modelos de aba/opção do menu do jogo. Só o **anfitrião** muda os valores (com − / +); quem tem o
mod vê os valores do anfitrião; os valores ficam salvos na config dele.

| Opção | Valores |
|---|---|
| Quantidade de Fantasmas | 0 a **15** (0 = desligada) |
| Chance | 0% a 100%, de 10 em 10 (como no jogo: **cada vaga** sorteia a chance separadamente) |
| Recarga: Piscar Luz / Sabotar / Portas / Sinalizar / Assombrar | 5 s a **35 s**, de 2,5 em 2,5 |
| Duração: Piscar Luz / Assombrar | 2,5 s a **35 s**, de 2,5 em 2,5 |
| Permitir Sabotar | Sim / Não |

**Quantos fantasmas saem de verdade:** com chance 100%, sai **exatamente** a quantidade escolhida — desde que existam
tripulantes com o mod suficientes. O Among Us tem no máximo 15 jogadores e sempre pelo menos 1 impostor, então numa sala
cheia o máximo possível é **14** fantasmas (15 − impostores). Escolhendo 15 com 14 tripulantes com mod, os 14 viram
fantasmas — sem erro e sem repetir ninguém. Quem não tem o mod nunca é sorteado (não teria os botões).
Testado no sorteio: 15/15 → 15, 15/14 → 14, 15/12 → 12, 0 → nenhum, chance 50% em 10 vagas → ~5 em média.

## Como funciona
- No começo da partida o **anfitrião** sorteia o Caça ao Fantasma entre os **tripulantes que têm o mod**
  (sem o mod a pessoa não teria os botões). Só o escolhido é avisado.
- Quando ele **morre**, aparecem os botões (clonados do botão de matar do jogo: mesmo tamanho, contador de recarga,
  aceso/apagado nativos). Somem em reuniões e na expulsão.
- **Tudo é validado no anfitrião** (`GhostHost`): é o fantasma? está morto? partida rodando? sem reunião? habilidades
  bloqueadas? recarga? pedido repetido (nonce)? O cliente só pede.

| Botão | O que faz | Quem sente o efeito |
|---|---|---|
| **FALAR** (sua imagem) | Abre a janela de seleção de jogador do jogo (menu do Metamorfo, o mesmo tipo de janela que o EHR usa), só com **tripulantes vivos** enviados pelo anfitrião. Depois, a próxima mensagem digitada no chat vira a mensagem espiritual, privada. | Só o destinatário |
| **PISCAR LUZ** (sua imagem) | A luz pisca ~4×/s por `DuracaoPiscarLuz` s. Muda só o raio de luz do **próprio impostor** (`ShipStatus.CalculateLightRadius` no cliente dele). | Só impostores (com mod) |
| **SABOTAR** | Abre uma fileira com as sabotagens **que o mapa tem** (luzes, reator/sísmico/colisão, O2, comms, cogumelos). | Todos (sabotagem normal) |
| **PORTAS** | Fecha as portas da sala mais próxima do fantasma (até 4 unidades). Respeita a recarga de portas do jogo. | Todos |
| **SINALIZAR** | Sinaliza o corpo mais próximo (até 3 unidades): aviso com nome e sala + corpo destacado em amarelo. | Tripulantes vivos (com mod) |
| **ASSOMBRAR** | Jogador vivo mais próximo (até 2,5 unidades). Se for impostor, fica lento por `DuracaoAssombrar` s. O fantasma recebe a mesma resposta em qualquer caso (não revela o papel). | Só impostores (com mod) |

### Regras da mensagem espiritual (validadas no anfitrião)
- 1 envio por partida; até 100 caracteres; vazia é recusada; a mesma mensagem para o mesmo destinatário é recusada.
- Destinatário precisa ser tripulante vivo e conectado (impostor nunca aparece na lista e é recusado no host).
- Pode citar **1** impostor. Citando **2 ou 3**, cada nome de impostor vira `*` e as habilidades ficam
  **bloqueadas para sempre** nessa partida.
- Nomes reconhecidos sem diferenciar maiúsculas/minúsculas, acentos e pontuação: `FULANO!`, `f.u.l.a.n.o`, `ful-ano`,
  `Fúlano` contam; `banana` **não** conta como `Ana` (o nome precisa começar e terminar em limite de palavra).

### Sabotar — regras
Recusa se: a opção está desligada (`PermitirSabotar`), o mapa não tem esse sistema, **já existe uma sabotagem ativa**
(sem duplicar) ou a recarga global de sabotagens do jogo não zerou. O anfitrião executa pelo mesmo caminho do jogo
(`ShipStatus.UpdateSystem(Sabotage, jogador, sistema)`) e **confere se o jogo ativou**; se o jogo recusar, o fantasma
é avisado e a recarga não é gasta.

## Boas-vindas
Texto exato: `OLÁ, SEJA BEM VINDO A ESSE MOD, APROVEITE, CRIADO POR ZAPZYN`
- Anfitrião: aparece no chat ao criar a sala.
- Quem entra **com o mod**: aparece no chat dele ao entrar.
- Quem entra **sem o mod**: o anfitrião manda a frase pelo chat normal do jogo, **só para essa pessoa**, ~3 s depois
  de entrar (tempo para o handshake chegar). Uma vez por entrada; se a cópia chegar a quem já viu, é descartada.

## Skin do criador
Não há imagem/arquivo da skin do ZAPZYN, e uma skin nova exigiria que todos os clientes tivessem o arquivo (quem não
tem veria o personagem sem roupa). Por isso: **a skin equipada pelo jogador é mantida** (cores e acessórios intactos)
e o ZAPZYN ganha a etiqueta **CRIADOR DO MOD** sob o nome, visível para quem tem o mod. Para não depender só do nome
(qualquer um pode se chamar ZAPZYN), preencha `FriendCodeDoCriador` na config. Ninguém mais é alterado.

## Compatibilidade com quem NÃO tem o mod (Among Us normal)
O mod não desliga nem contorna o anti-cheat da Innersloth e não esconde nada. Toda RPC do mod (210–219) é
**direcionada** e só vai para quem respondeu ao handshake; quem não tem o mod nunca recebe uma RPC desconhecida.

| Recurso | Sem o mod, na mesma sala |
|---|---|
| Entrar e jogar normalmente | Sim (o mod não muda a partida de quem não tem) |
| Boas-vindas | Sim, pelo chat normal (enviado pelo anfitrião) |
| Ser o Caça ao Fantasma | **Não** (não teria os botões; o sorteio só considera quem tem o mod) |
| Receber mensagem espiritual | Sim, pelo chat normal, privado, **se o anfitrião estiver vivo**; senão o envio é recusado e não é gasto |
| Sofrer PISCAR LUZ / ASSOMBRAR (impostor) | **Não** — o efeito roda no cliente do impostor |
| Ver corpo sinalizado | **Não** |
| Sabotagem e portas do fantasma | Sim (são sistemas normais do jogo, sincronizados pelo anfitrião) |
| Etiqueta do criador | Não aparece |
| Anfitrião sem o mod | Nada do Caça ao Fantasma funciona (o cliente avisa "O anfitrião não tem o mod") |

**Use salas privadas para testar.** Não verifiquei como os servidores oficiais tratam RPCs de mods; se houver
desconexões, teste num servidor próprio/privado.

## O que foi verificado aqui e o que NÃO foi
Verificado (automático, `build/build.sh`):
- Compila contra o BepInEx do FusionCore 0.045 e o interop do Among Us Android 2026.9.29 — **0 erros, 0 avisos**.
- 93 testes de lógica × 2 runtimes: detecção de nomes, censura/bloqueio, 1 envio, duplicatas, recargas, bloqueio
  permanente, nonce, sabotagens por mapa, sorteio só entre quem tem mod, boas-vindas sem duplicar (com/sem mod), criador.
- 58 testes contra as DLLs reais: todos os 14 patches do Harmony (alvo existe, 1 sobrecarga, nomes/tipos dos
  parâmetros), IDs das RPCs não colidem com as do jogo, valores de `SystemTypes`, métodos do jogo usados, ícones
  embutidos, versões de BepInEx/Il2CppInterop/HarmonyX/.NET iguais às do FusionCore, e a correção do Harmony/MonoMod no
  Android rodando o `AndroidSystem` real do MonoMod. Conferi que o teste reprova quando um parâmetro está errado.

**Não verificado — depende de teste no celular** (não há Among Us/Android aqui):
- A aba nova: posição ao lado das outras abas, rolagem até ela, o painel com as 10 opções (com rolagem) e os botões − / +.
- Os botões aparecerem e ficarem bem posicionados; a janela de seleção (o menu do Metamorfo sendo aberto por um
  fantasma); o campo de chat capturando a mensagem.
- O efeito visual do PISCAR LUZ (depende do jogo recalcular a luz a cada frame) e a lentidão do ASSOMBRAR.
- Se o jogo aceita a sabotagem pedida pelo anfitrião em nome de um tripulante morto (se recusar, o mod avisa).
- Entrega de chat para quem não tem o mod em todas as situações.

### Roteiro de teste (2–4 celulares, sala privada)
1. Todos com o mod. Anfitrião cria a sala → boas-vindas no chat dele; cada um que entra vê uma vez.
2. Um jogador **sem** o mod entra → recebe a boas-vindas no chat ~3 s depois; ninguém vê duplicada.
3. Abra Definições das Funções → aba roxa do fantasma; mude a quantidade (ex.: 3) e as recargas; feche e reabra:
   os valores continuam. Num celular com o mod que não é o anfitrião, a aba mostra os mesmos valores, sem − / +.
4. Inicie. No `LogOutput.log` do anfitrião aparece uma linha `Caça ao Fantasma: <nome>` por fantasma (com quantidade 3 e 3+ tripulantes com mod: 3 linhas). Esse jogador vê "Você é o CAÇA AO FANTASMA!".
5. Mate o fantasma. Confira os 6 botões, recargas e mensagens de recusa (ex.: PORTAS longe de porta → "Nada por perto").
6. FALAR → lista sem impostores → escolha → digite "o impostor é <nome>" → só o destinatário recebe.
   Numa 2ª partida, cite 2 impostores → nomes viram `*` e os botões ficam bloqueados.
7. PISCAR LUZ → só o impostor (com mod) vê a luz piscar. ASSOMBRAR perto do impostor → ele fica lento.
8. SABOTAR → só aparecem sabotagens do mapa; com uma ativa, a 2ª é recusada.
9. Envie o `LogOutput.log` se algo falhar (procure por `Caça ao Fantasma`).

## Compilar
`build/build.sh` (precisa de .NET SDK 10 e runtime 6; acesso a nuget.org, nuget.bepinex.dev e raw.githubusercontent.com).
Baixa o BepInEx do FusionCore, gera o interop do jogo, roda os testes, compila e copia para `dist/CacaAoFantasma.dll`.

## Instalar
Ver `dist/INSTALL.md`.

## Trocar os ícones
FALAR e PISCAR LUZ usam as imagens que você enviou; SABOTAR, PORTAS, SINALIZAR e ASSOMBRAR são provisórios.
Para trocar sem recompilar, coloque PNGs com fundo transparente em
`BepInEx/config/CacaAoFantasma/` com os nomes `falar.png`, `piscar_luz.png`, `sabotar.png`, `portas.png`,
`sinalizar.png`, `assombrar.png`.

## Código
`src/Core/GhostHunt/` (lógica pura, testada) · `src/Plugin/GhostHunt/` (jogo: rede, host, cliente, interface, ganchos)
· `src/Plugin/CacaAoFantasmaPlugin.cs` · `src/Plugin/MonoModAndroidFix.cs` + `src/Core/MonoModHome.cs` (correção do
Harmony/MonoMod no Android: `/data/.cache` sem permissão) · `src/Plugin/Resources/` (ícones) · `tests/` · `build/`.
