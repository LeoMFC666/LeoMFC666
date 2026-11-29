# Instalação — Caça ao Fantasma v1.1.0 (FusionCore, Android)

Criado por **ZAPZYN**. Plugin BepInEx compilado para o **BepInEx Fusion 6.0.0-fusion.621** que o FusionCore 0.045 traz.
Mod independente: é só um arquivo, `CacaAoFantasma.dll`.

## Passos
1. Instale o Among Us da Play Store e o APK do FusionCore ([Releases](https://github.com/All-Of-Us-Mods/FusionCore/releases)).
2. Abra o FusionCore, escolha **Among Us** e inicie uma vez (ele extrai o BepInEx e cria as pastas). Feche o jogo.
3. Copie `CacaAoFantasma.dll` para:
   `/storage/emulated/0/FusionCore/com.innersloth.spacemafia/BepInEx/plugins/`
4. (Opcional) Copie `dev.zapzyn.cacaaofantasma.cfg` para:
   `/storage/emulated/0/FusionCore/com.innersloth.spacemafia/BepInEx/config/`
   (sem ele, o arquivo é criado com os valores padrão na primeira execução).
5. (Opcional) Ícones próprios: PNGs com fundo transparente em
   `/storage/emulated/0/FusionCore/com.innersloth.spacemafia/BepInEx/config/CacaAoFantasma/`
   (`falar.png`, `piscar_luz.png`, `sabotar.png`, `portas.png`, `sinalizar.png`, `assombrar.png`).
6. Abra o Among Us pelo FusionCore.
7. O **anfitrião** precisa ter o mod. Para receber a função, o jogador também precisa ter o mod.

## Configurar no jogo
Na sala de espera, o anfitrião abre **Definições do Jogo → Definições das Funções** e toca na aba roxa do fantasma
(a última): quantidade (até 15), chance e tempos (até 35 s). Fica salvo automaticamente.

## Como verificar que carregou
Arquivo: `/storage/emulated/0/FusionCore/com.innersloth.spacemafia/BepInEx/LogOutput.log` (feche o jogo antes de abrir).
- `[Info   :Caça ao Fantasma] Caça ao Fantasma v1.1.0 carregado — criado por ZAPZYN.` — os 14 patches do Harmony foram aplicados.
- Pode aparecer antes `[MonoMod/Android] ...` — é a correção da pasta de cache do Harmony no Android agindo.
- **Não** deve haver `UnauthorizedAccessException` nem `'/data/.cache'`.
- No jogo: ao criar a sala aparece no chat `OLÁ, SEJA BEM VINDO A ESSE MOD, APROVEITE, CRIADO POR ZAPZYN`.
- No início da partida, no log do anfitrião: `Caça ao Fantasma: <nome> (<id>).`

## Se não carregar
- Versão do jogo diferente de 2026.9.29 → recompile (ajuste `GamelibsVersion` em `build/GameLibs/GameLibs.csproj`,
  apague `.fusioncore/` e rode `build/build.sh`).
- Android 16: issue aberta [#24](https://github.com/All-Of-Us-Mods/FusionCore/issues/24) do FusionCore — o jogo fecha mesmo sem mods.
- Me envie o `LogOutput.log` inteiro.
