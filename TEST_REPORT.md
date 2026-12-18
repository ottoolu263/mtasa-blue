# Relatório de testes de 17/12/2026

Base `multi-client` em `50e0f772565c16326a9f12323d443e00e9ce106a`. Windows, Release Win32, MSVC v143, SDK 10.0.26100.0, CEF 152.0.5+gb129680. A validação da correção final foi feita pelo terminal, sem iniciar o jogo ou assumir o controle do computador.

## Testes aprovados

| Verificação | Evidência e alcance |
| --- | --- |
| Compilação | O MSBuild resolveu unrar.lib, detours.lib e cryptopp.lib nas pastas dos projetos e produziu loader.dll. Os alvos do cliente, o launcher WPF e DevAudio.dll foram compilados para a saída Build/DevBin. |
| Concorrência na leitura de DLLs | LoaderTest.cpp usa o código de FileSystem.cpp. Com um leitor mantido aberto, 4 de 4 tarefas concluíram 10 passagens cada, incluindo cópia ou comparação de loader.dll e verificação de SHA-256. A leitura concorrente com uma gravação aberta continuou sendo recusada com erro 32. |
| Perfis e recuperação | Cinco processos de teste obtiveram os IDs 01 a 05. A colisão em 02 foi recusada. Após o encerramento forçado do processo de teste 02, o número voltou a ficar disponível. Em outro caso a reserva de 07 permaneceu com o filho até ele sair. Caminhos Unicode, URI e rejeição de argumentos inválidos passaram. |
| CEF isolado | Quatro processos independentes do CEF, em duas rodadas. Em cada uma, quatro pinturas confirmadas e códigos de saída 0, 0, 0, 0. A página local só produz o pixel esperado se o JavaScript ler o ID correto de localStorage. A primeira rodada grava o valor e a segunda o reutiliza. O teste usa renderização fora da tela. |
| Scripts | Análise sintática dos scripts PowerShell de dev sem erros. |

Para repetir os testes, siga [BUILD_DEV.md](BUILD_DEV.md). Os registros desta compilação ficam em `Build/release-verified.log` e `Build/loader-test.log` no checkout local. As sondas usam perfis temporários sob Build.

## Falhas observadas e correções

- O ambiente original não tinha o toolset v145. O MSBuild reportou MSB8020. O caminho de compilação usado nesta máquina foi o v143. Não se estabeleceu uma comparação completa de duas builds limpas com o mesmo toolset.
- Uma tentativa de link com OutDir global falhou em unrar.lib com LNK1181. A compilação pelo alvo da solução mantém as referências de projeto. A tentativa de substituir loader.dll aberta em Bin gerou LNK1104. A saída separada evita gravar nessa pasta durante a recompilação.
- Ao abrir jogos em paralelo anteriormente, houve erro de compartilhamento em vorbis.dll e mtasa.dll. O teste nativo passou após liberar a leitura simultânea na variante de desenvolvimento. A repetição no jogo ainda está pendente.
- Permaneceram três avisos LNK4217 em Game SA relativos a OpenMemWrite, CloseMemWrite e ismemset. O linker produziu game_sa.dll. Não houve alteração nesses símbolos.

## Evidência parcial de etapas anteriores

Antes da separação em Build/DevBin, o cliente chegou ao servidor local em 127.0.0.1:22003. Houve observação de janelas e títulos próprios para 01, 02 e 04 e registro de sucesso nas chamadas de AppID. Nos logs locais de 01 e 02 constou CefInitialize OK. O teste isolado da interface do painel gravou nome e nickname em um perfil temporário. Essas observações não certificam uma sessão completa com quatro jogadores na distribuição final.

## Validação manual pendente

1. Abrir de um a quatro jogos pela distribuição. Verificar conexão, títulos, botões na barra, foco e encerramento individual.
2. Usar os mesmos resources de CEF em todos os jogos. Conferir HTML, entrada de dados, JavaScript ↔ Lua, recarga, reconexão, fechamento em ordens diferentes e ausência de janelas Chromium extras.
3. Confirmar persistência de nickname e configurações independentes, disposição das janelas, restauração e áudio por PID. O teste de encerramento inesperado foi feito apenas em processo de teste.
4. Comparar os mesmos resources com a versão oficial correspondente, incluindo API Lua, eventos, DX e navegador. Não há resultado de equivalência funcional nesta etapa.

## Auditoria e limitações

O diff do cliente concentra as mudanças no gerenciamento de instâncias, inicialização, arquivos, identificação do HWND e raiz do CEF. Em CProxyDirect3D9.cpp os pontos de alteração definem o título, os ícones e o identificador da janela. Em CClientGame.cpp a mudança é o caminho do cache nativo. A revisão não encontrou alterações nas APIs de Lua, na ponte com JavaScript, no código de rede, nos controles de desempenho, no anticheat, no serial ou no servidor. Não houve alteração em resources. A auditoria de código não substitui a comparação em execução.

A configuração pessoal do GTA pode continuar compartilhada e o Windows pode gerar dumps globais. O painel só move janelas que caibam no espaço disponível e só controla sessões de áudio identificadas de forma inequívoca. Consulte [README_DEV.md](README_DEV.md) para os demais limites.

## Distribuição inicial verificada

A distribuição de 17/12/2026 às 22h26 contém 38 DLLs e 5 executáveis x86, com 15 PDBs separados. O script conferiu os cabeçalhos PE, os arquivos de dados essenciais e os hashes dos binários copiados. A recompilação independente com -LoaderOnly -Test também passou. O SHA-256 de loader.dll na saída e na distribuição foi `A899F38FC2BC7B05B95F9F0E106494F563033251B75955331177E59A7FED780C`.

O dumpbin identificou 112 nomes distintos de DLLs nas importações dos executáveis e bibliotecas. Excluídos os contratos de API do Windows, todos os nomes foram encontrados na distribuição ou em SysWOW64 desta máquina. DevAudio.dll expõe SetGameAudio. A checagem é estática e não avalia resolução dinâmica ou carga pelo jogo.

## Atualização do launcher e dos ícones

- O painel de 32 bits detectou o processo de 64 bits da instalação Custom pelo caminho, exibiu o PID e desativou o botão. A sessão existente permaneceu em execução. Não houve interação com a tela ou o console do usuário.
- O teste de abertura usou um programa temporário de 64 bits sem rede. Confirmou persistência do caminho selecionado, pasta de trabalho com espaços e Unicode, ausência de argumentos, detecção do PID correto mesmo com outro processo de mesmo nome, recusa de duplicata e liberação após saída.
- A interface WPF foi renderizada em memória. Os quatro ícones de jogadores foram distintos e o primeiro diferiu do ícone do launcher. Foram verificadas a importação de ICO, a rejeição de um arquivo inválido sem substituir a cópia anterior e a volta ao padrão. O teste usa uma pasta própria.
- Em duas janelas Win32 ocultas, WM_GETICON e GetIconInfo confirmaram os tamanhos pequeno e grande após a aplicação pela rotina usada no cliente. O teste confirmou a reutilização do identificador do ícone grande.
- O servidor de produção ou desenvolvimento instalado não foi iniciado nem reiniciado no teste. A apresentação dos ícones na barra de tarefas durante o jogo e o uso do console real após abrir pelo botão ficam para validação manual.
- A recompilação registrou dez avisos em CMultiplayerSA_CrashFixHacks.cpp sobre funções existentes que poderiam ser estáticas. Esse arquivo permaneceu inalterado. Consulte `Build/server-icons.log` para o registro local.
- As duas rodadas do CEF passaram com quatro pinturas cada e todos os códigos de saída zero. O Chromium registrou acesso negado ao consultar a capacidade de geolocalização do Windows. O teste não usa localização e nenhuma permissão foi alterada.
- Distribuição Release-20261217-224141 verificada com 38 DLLs e 5 executáveis x86, 15 PDBs e 113 nomes distintos importados. Não faltaram DLLs na verificação estática da distribuição e de SysWOW64, excluídos contratos de API. O Windows extraiu o ícone 32 × 32 do executável.
