# Registro de desenvolvimento

- Base limpa em multi-client, 50e0f772565c16326a9f12323d443e00e9ce106a. Base comum com origin/master em 322a139950084bd3d4e64fa071beebadf78b8b84. O único commit posterior relaxa verificações de abertura duplicada no loader e aplica duas mudanças no GTA em CCore::ApplyHooks. Não estender esses patches.
- Fluxo mapeado em launch → loader → cópia de execução do GTA → loader-proxy → InitializeCore → CreateDevice / CreateDeviceEx e cefweb → CEFLauncher. A raiz compartilhada induz ProcessSingleton no CEF 152. Outras áreas compartilhadas incluem o watchdog, a pasta de dados do loader e o File Cache Path.
- Preparação concluída com Premake, CEF 152.0.5+gb129680, Unifont, Discord, install_data e netc.dll. VS 2026 ausente, MSB8020 no Win32 Release original. Referência alternativa em Build/reference.txt com v143.

## 17/12/2026 — entrega

- Implementados os perfis com reserva herdada, diretórios separados, raiz do CEF, identificação das janelas e launcher externo. Ver CHANGELOG_DEV.md.
- Corrigida a leitura de DLLs compartilhadas pelo loader. Resolvido LNK1181 pela compilação via solução e preservação dos caminhos das bibliotecas estáticas. Saída da variante em Build/DevBin para evitar substituir DLLs em uso.
- Compilação Release Win32 com v143 e recompilação independente de Client\Loader aprovadas. Testes de concorrência, perfis e duas rodadas de CEF concluídos sem erros. Registros em Build/release-verified.log e Build/loader-test.log.
- Distribuição verificada em ../MTA-Dev/Release-20261217-222629. Consulte TEST_REPORT.md para as limitações e a lista de testes manuais reservados ao usuário. Nenhuma instalação oficial, servidor ou resource foi substituído.

## 17/12/2026 — servidor e ícones

- Entrega atual em ../MTA-Dev/Release-20261217-224141, com a anterior preservada. O botão de início local procura a instalação Custom e abre o console normal. A seleção de outro executável é persistente. O painel detectou o servidor existente sem alterar o processo.
- Ícones automáticos e personalizados, logo próprio e validação de ICO implementados. O script de build passou com -UseVS2022 -Incremental -Test. Evidências em Build/server-icons.log, Build/Launcher.png e TEST_REPORT.md.
- Distribuição validada com 38 DLLs, 5 executáveis, 15 PDBs e ícone do launcher extraído pelo Windows. Restam os testes manuais do console real e da barra com o jogo.
