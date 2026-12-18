# Compilar o cliente de desenvolvimento

## Ambiente

- Branch `multi-client` de imfelipedev/mtasa-blue. Referência inicial `50e0f772565c16326a9f12323d443e00e9ce106a`. Ancestral comum com origin/master em `322a139950084bd3d4e64fa071beebadf78b8b84`.
- O [guia do projeto](https://wiki.multitheftauto.com/wiki/Compiling_MTASA) orienta usar Visual Studio 2026, Desenvolvimento para desktop com C++, MFC x86/x64 v145, Windows SDK e DirectX SDK legado. O projeto usa C++23 e não fixa o número do Windows SDK. A configuração do cliente é Release Win32.
- A alternativa validada aqui usa Build Tools 2022, MSVC 14.44.35207, v143, Windows SDK 10.0.26100.0 e DirectX SDK June 2010 em DXSDK_DIR. O script usa stdcpplatest e um adaptador para o compilador de recursos que inclui winres.h do SDK em Build/afxres.h. Nenhum componente foi instalado no sistema para trocar o toolset.
- O launcher usa WPF do .NET Framework do Windows, csc.exe da pasta v4.0.30319 e uma DLL C++ x86 para Core Audio e prévias de ícones. O script gera Build/Launcher.ico com nove resoluções de 16 a 256 pixels antes de compilar a interface. Use PowerShell 7 para os scripts. O Premake já está em utils.
- A execução exige uma instalação compatível e legítima de GTA San Andreas. Os arquivos do GTA não são incluídos. O módulo de rede binário netc.dll vem da ação oficial install_data. Se o download falhar, consulte o endereço configurado em utils/buildactions/install_data.lua. Não copie DLLs de outra instalação.

## Comandos a partir da raiz do repositório

Para preparar uma cópia nova, com download das dependências oficiais, use uma das linhas.

```powershell
.\dev\Build.ps1 -Prepare -Test -Package
.\dev\Build.ps1 -Prepare -UseVS2022 -Test -Package
```

Para recompilar no ambiente desta máquina, já preparado, escolha conforme a tarefa.

```powershell
# Compilar apenas o loader e verificar leituras concorrentes
.\dev\Build.ps1 -UseVS2022 -Incremental -LoaderOnly -Test
# Recompilar o cliente e criar uma distribuição separada
.\dev\Build.ps1 -UseVS2022 -Incremental -Test -Package
# Gerar novamente os projetos quando mudar o Premake ou a lista de fontes
.\dev\Build.ps1 -UseVS2022 -Test -Package
# Empacotar os binários já compilados
.\dev\Package.ps1
```

Sem `-UseVS2022` o script procura o VS 2026. As ações Premake chamadas por `-Prepare` são install_cef, install_unifont, install_discord e install_data. Usam os scripts do repositório. Não use `-Prepare` durante testes pelo antigo diretório Bin, pois install_data grava dados padrão nesse diretório. Os scripts não instalam resources no servidor.

A geração usa `MTA_DEV_MULTICLIENT=1` somente no processo de geração. Os módulos do cliente selecionados recebem o define. A solução fica em Build/MTASA.sln. Os programas desta variante vão para Build/DevBin. As bibliotecas como unrar.lib, detours.lib e cryptopp.lib continuam em Build/bin/x86/Release. Não passe um OutDir global ao MSBuild, pois ele redireciona também as referências de projeto. O script compila a solução com as dependências do alvo Client\Loader.

A etapa de distribuição cria uma pasta nova `MTA-Dev\Release-AAAAMMDD-HHmmss` ao lado do repositório e registra o caminho em Build/package-path.txt. Ela verifica os arquivos necessários, a arquitetura PE e a integridade da cópia. Símbolos disponíveis ficam em Symbols. Execute o launcher dessa distribuição para manter a árvore de compilação livre. Não sobreponha a pasta de instalação oficial. A distribuição é destinada ao uso local e inclui licenças do projeto e do CEF.

A opção `-Test` inclui `dev/Test-Launcher.ps1`. O teste usa um executável temporário de 64 bits sem rede, testa janelas Win32 ocultas e renderiza a interface em memória em Build/Launcher.png. Os testes não iniciam o jogo nem o servidor instalado.

## Atalhos de desenvolvimento

```powershell
.\dev\Start-2.ps1
.\dev\Start-4.ps1
.\dev\Start.ps1 -Count 3
```

Esses atalhos iniciam diretamente o cliente de Build/DevBin. Para configurar uma conexão pelo painel, abra MTA Dev Launcher.exe na distribuição. Para voltar a gerar o projeto original da branch, execute o Premake sem MTA_DEV_MULTICLIENT. Isso preserva as mudanças que já existiam na branch multi-client.

## Diagnóstico de compilação

- MSB8020 indica toolset indisponível. Nesta máquina selecione `-UseVS2022`.
- LNK1181 em unrar.lib indica que a referência de biblioteca não foi resolvida. Recrie a solução com o script sem `-Incremental` e mantenha os diretórios por projeto.
- LNK1104 ao substituir um executável ou uma DLL pode indicar arquivo em uso. Feche normalmente apenas os jogos da árvore que está sendo recompilada. Testar pela distribuição evita esse conflito.
- Se o loader identificar erro 32, veja o nome do arquivo em data/report.log do perfil. A variante atual permite leitores simultâneos e preserva a exclusividade de escrita. Não há motivo para elevar permissões para resolver um conflito de compartilhamento.
