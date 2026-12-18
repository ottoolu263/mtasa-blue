# Alterações de desenvolvimento

## Servidor local e ícones de perfil

- Em dev/LocalServer.cs, o painel localiza o servidor de 32 ou 64 bits, permite mudar de instalação e confere o caminho do processo com QueryFullProcessImageName. A abertura usa o diretório do executável, sem argumentos. O processo segue independente do launcher.
- Em Shared/sdk/DevProfileIcon.h, um gerador comum de ícones usa GDI+ para a marca do painel e os números de cada jogador. DevWindow.h mantém os dois tamanhos válidos ao recriar janelas e aplica WM_SETICON. A variante de desenvolvimento dispensa a reaplicação posterior do ícone padrão em CProxyDirect3D9.cpp.
- Em dev/ProfileIcons.cs e dev/Audio.cpp, a prévia WPF usa o mesmo desenho da janela. A rotina nativa de prévia fica na DLL externa do launcher. Não há export novo para resources. A validação de ICO ocorre sobre uma cópia temporária antes de substituir o arquivo do perfil.
- Testes em dev/Test-Launcher.ps1, dev/ServerTest.cs, dev/WindowIconTest.cpp e no modo de teste de dev/Launcher.cs.

## Origem e fluxo

A comparação de `50e0f7725` com a base `322a13995` mostrou um commit da branch em quatro arquivos. A branch já relaxava verificações de instância única no loader e aplicava duas alterações em CCore::ApplyHooks. Esses trechos de memória preexistentes não foram estendidos. A branch mantinha os caminhos dos dados compartilhados.

O fluxo começa no WinMain de Multi Theft Auto.exe, passa pelo DoWinMain do loader e pela preparação dos arquivos do GTA. O jogo carrega o proxy e o core. A inicialização do CEF ocorre sob demanda em CCore::GetWebCore. O navegador usa o CEFLauncher.exe e CEFLauncher_DLL.dll com CefExecuteProcess.

## Defeitos encontrados

1. A build fixa CEF 152.0.5+gb129680, Chromium 152.0.7977.54 para Windows x86. A [documentação desse commit](https://raw.githubusercontent.com/chromiumembedded/cef/b129680/include/internal/cef_types.h) e a [referência da série 152](https://cef-builds.spotifycdn.com/docs/152.0/structcef__settings__t.html) descrevem a exclusividade de root_cache_path desde a versão 120. Sem raiz explícita o valor de cache_path era usado como raiz. Todas as sessões apontavam para MTA/CEF/cache. Isso gera disputa pelo ProcessSingleton e permite encaminhamento de uma nova abertura ao processo anterior. É uma causa concreta de conflito. Não foi capturado um rastreamento de cada janela externa da versão anterior.
2. A execução simultânea expôs também o erro Win32 32 durante a cópia e comparação de vorbis.dll e mtasa.dll. O loader usava compartilhamento zero inclusive em leituras. Permitir FILE_SHARE_READ em quatro aberturas de leitura evita disputar a origem. O destino continua privado, a gravação exclusiva e as comparações e hashes originais são preservados.
3. O LNK1181 de unrar.lib veio de um OutDir global aplicado na tentativa de link isolada. O comando passou a usar o alvo da solução e as pastas originais das bibliotecas. A saída de testes é separada das cópias em uso para evitar LNK1104.

## Principais arquivos

| Arquivo ou área | Responsabilidade |
| --- | --- |
| premake5.lua, dev/Build.ps1, dev/Package.ps1 | Opção de build, geração, dependências, compilação e distribuição |
| Shared/sdk/CDevInstanceManager.h | Diretórios, ID da execução, reserva exclusiva, herança e log |
| Client/launch/Main.cpp e DevCommandLine.h | Opções privadas, validação, reserva e AppID antes da carga do loader |
| Client/loader/Main.cpp, MainFunctions.cpp, Utils.cpp, Install.cpp, CInstallManager.cpp e FileSystem.cpp | Abertura com herança seletiva, controle de arquivos, migrações e recuperação |
| Client/cefweb/CWebCore.cpp e CWebApp.h | Raiz e log exclusivos, retorno de inicialização e tratamento de relançamento |
| Client/core/Core.cpp, DevWindow.h e DXHook/CProxyDirect3D9.cpp | AppID do processo e do HWND, título e identificação na criação da janela |
| Shared/sdk/SharedUtil.File.hpp e SharedUtil.Misc.hpp | Caminhos graváveis, estado de versão e diagnóstico por perfil |
| Client/core/CClientVariables.cpp e CScreenShot.cpp | Nickname pelo mecanismo nativo e diretório de capturas |
| Client/mods/deathmatch/logic/CClientGame.cpp | Destino da árvore nativa de downloads e dados privados |
| dev/Launcher.cs, Launcher.xaml, Launcher.manifest e Audio.cpp | Painel externo, janelas, DPI e sessões de áudio |
| dev/LoaderTest.cpp, Probe.cpp, CefTest.cpp e Test*.ps1 | Testes locais sem rodar o GTA |

## Detalhes de isolamento

O WinMain reserva o arquivo instance.lock com compartilhamento zero. STARTUPINFOEXW limita a herança do jogo ao handle reservado. O core remove o sinalizador de herança antes de criar subprocessos. O último fechamento libera a reserva, mesmo se o pai sair primeiro. O loader usa o PID devolvido pelo CreateProcessW e não tenta adivinhar um processo por nome. Os subprocessos CEF não reservam um novo perfil.

O CEF usa o mesmo caminho absoluto para root_cache_path e cache_path de um perfil. Perfis diferentes não compartilham essa raiz. O Chromium administra cookies, IndexedDB, armazenamento local, cache de GPU e código dentro de seu contexto. SessionStorage continua seguindo a duração da sessão. Não há configurações novas de persistência, portas de depuração ou substituição do contexto global. O callback de relançamento consome uma eventual segunda abertura da mesma raiz. Os argumentos nativos do CEFLauncher, a autenticação IPC, a pasta de bibliotecas e locales e a restauração do diretório de trabalho foram mantidos. O encerramento original evita chamar CefShutdown no destrutor do CWebCore devido ao travamento descrito no próprio código. O teste independente executa CefShutdown normalmente.

O AppID MTA.DevClient.InstanceNN é atribuído ao processo e via IPropertyStore à janela nos dois pontos originais de definição do título. O painel usa a marca MTA.Dev.Profile e a imagem do processo para identificar cada janela. Não existe laço de reescrita de títulos. A atualização da lista de jogadores ocorre a cada dois segundos apenas no painel.

A execução de scripts, a comunicação Lua/JavaScript, a sincronização, os limites de FPS, a aceleração, a qualidade e as prioridades não foram ajustados. Nenhum comando novo foi exposto aos resources.
