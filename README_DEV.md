# MTA Dev Launcher para Windows

Cliente local para testar resources de roleplay em mais de uma sessão. Use a pasta de distribuição inteira, separada do MTA oficial. A build é customizada. A aceitação de conexões, de múltiplos jogadores e de seriais iguais continua a critério do servidor.

## Início rápido

1. Abra **MTA Dev Launcher.exe**. Para testar o servidor local, mantenha `127.0.0.1`, porta `22003`, e marque **Conectar**. O launcher usa a URI nativa `mtasa://127.0.0.1:22003`. Host e porta são salvos ao pedir a conexão. Não há campo para senha.
2. Em **Abrir perfis livres**, os botões de 1 a 4 iniciam a quantidade indicada imediatamente. O campo ao lado aceita outra quantidade. Acima de quatro há uma confirmação para evitar aberturas acidentais.
3. Para abrir jogadores específicos, selecione as linhas com Ctrl ou Shift e clique em **Abrir seleção**. As quatro primeiras linhas aparecem mesmo antes de existirem arquivos. **Novo perfil** cria o próximo número. Com o perfil fechado, preencha o nome e o nickname e clique em **Salvar**.
4. **Focar**, **Minimizar**, **Restaurar** e **Encerrar** atuam sobre os jogos selecionados. **Encerrar todas** envia WM_CLOSE às janelas de desenvolvimento reconhecidas. Fechar o painel mantém os jogos abertos. Uma janela ainda em inicialização pode aparecer como **Em uso** antes de ter PID na lista.
5. Abra **Logs**, **Configurações** ou **Pasta** para inspecionar o perfil selecionado. O launcher identifica jogos já abertos pelo marcador da janela e pelo caminho do executável do perfil. Versões de desenvolvimento que compartilhem esta raiz também podem ser reconhecidas.

## Servidor local

**Iniciar servidor** abre o console normal do MTA Server, na pasta do executável. Fechar o launcher ou clicar em **Encerrar todas** deixa o servidor aberto. Use o console do próprio servidor para encerrá-lo normalmente.

O painel procura primeiro a instalação MTA San Andreas 1.6 Custom e depois a 1.6, dando preferência à versão de 64 bits de cada instalação. Use **Escolher .exe** para indicar `MTA Server64.exe` ou `MTA Server.exe` em outra pasta. A escolha é gravada em `%LOCALAPPDATA%\MTA-Dev\server-exe.txt`. Passe o mouse sobre o nome para conferir o caminho. Se mover o arquivo escolhido, selecione-o novamente.

Quando o processo do mesmo executável está aberto, o botão mostra **Ativo · PID** e bloqueia uma nova abertura. Isso confirma a presença do processo. Aguarde o console informar que o servidor está pronto antes de conectar os jogadores. O endereço e a porta no painel são usados pelos clientes. O launcher não reconfigura o servidor, seus resources ou suas portas.

## Ícones

O launcher usa um M verde-água. Cada janela do jogo recebe um ícone com a cor e o número exibidos na lista. As cores se repetem a cada oito perfis. Para personalizar, selecione um perfil fechado, clique em **Trocar ícone** e escolha um arquivo `.ico` de até 4 MB. O launcher guarda uma cópia no perfil e mostra a prévia imediatamente. **Padrão** remove a cópia e restaura o ícone numerado. Essas ações dispensam o botão **Salvar**. O arquivo original escolhido permanece intacto.

## Executar sem o painel

No PowerShell, dentro da distribuição, escolha uma das linhas.

```powershell
& '.\Multi Theft Auto.exe'
& '.\Multi Theft Auto.exe' --dev-profile=02
& '.\Multi Theft Auto.exe' --dev-profile=03 '--dev-profile-name=Teste local' --dev-separate-taskbar mtasa://127.0.0.1:22003
```

Sem argumentos o cliente reserva o menor número livre. A forma canônica é 01, 02, …, 99, 100, até nove dígitos. Não use 0, caminhos ou zeros extras. Um perfil ocupado é recusado. O nome na linha de comando vale para aquela execução. A separação da barra de tarefas já é o padrão desta build. O launcher retira essas opções antes do parser do MTA e recusa opções que redirecionariam os dados do Chromium.

## O que é isolado

Cada perfil usa `%LOCALAPPDATA%\MTA-Dev\profiles\NN\`.

| Local | Conteúdo |
| --- | --- |
| `config` | coreconfig.xml, preferências, cache da lista de servidores e presets salvos |
| `logs` | manager.log, console, clientscript.log, logfile.txt, cefdebug.txt e arquivos de crash quando produzidos |
| `logs\dumps\private` | Dumps internos gerados pelo cliente |
| `cef\cache` | Raiz do Chromium e armazenamento do contexto global |
| `cef\browserdata.xml` | Dados de permissões geridos pelo MTA |
| `downloads` | Árvores nativas resources e priv |
| `data` | report.log, arquivos de execução do GTA e dados locais |
| `screenshots` | Capturas feitas pelo cliente |
| `profile.ini` | Nome e edição de nickname a aplicar na próxima carga |
| `icon.ico` | Cópia opcional do ícone escolhido no launcher |
| `instance.lock` | Reserva do perfil enquanto o Windows mantiver o arquivo aberto |

Configurações do launcher ligadas à versão e contadores de inicialização usam `HKCU\Software\MTA-Dev\profiles\NN`. A descoberta do GTA ainda pode ler o caminho comum da instalação. Dados de rede, serial e autenticação permanecem a cargo dos mecanismos originais. Não há importação automática de configurações ou credenciais oficiais.

O primeiro nickname é Dev_NN. O editor do painel aceita 3 a 22 caracteres entre letras ASCII, números, hífen e sublinhado. A edição é aplicada ao carregar as variáveis do cliente. Mudanças posteriores no jogo continuam no XML. Para redefinir as preferências, feche aquele perfil, faça uma cópia de segurança e renomeie `config\coreconfig.xml` para `coreconfig.xml.bak`. Para reverter, restaure a cópia com o perfil fechado. O nome, os dados do navegador e as preferências no registro têm armazenamento próprio.

## Janelas e áudio

O painel move janelas com bordas sem alterar o tamanho nem a resolução interna. Escolha o modo janela no MTA e uma resolução que caiba nas células do layout. Restaure janelas minimizadas ou maximizadas antes de organizar. A área útil de cada tela exclui a barra de tarefas. **Principal** dá preferência à seleção. **Desfazer** usa as posições guardadas em memória para o mesmo conjunto de janelas.

O volume e o mudo usam sessões de saída do Windows atribuídas exclusivamente ao PID do jogo. **Só esta** ativa a selecionada e silencia as outras sessões identificadas. Sessões compartilhadas, ausentes ou pertencentes a subprocessos não são alteradas. Não há controle automático em segundo plano.

## Diagnóstico

- Em `logs\manager.log`, compare o número do perfil, o identificador da execução, os PIDs e o resultado do AppID. `hr=0` indica sucesso da chamada do Windows. O agrupamento visual depende do shell. O ícone de cada janela é aplicado durante a abertura. O Explorer pode manter ícones de atalhos fixados em cache.
- O MTA inicializa o CEF sob demanda. Depois de usar um resource com navegador, procure `CefInitialize OK`. Em caso de falha, veja o código de saída, `logs\cefdebug.txt`, `logs\logfile.txt` e `data\report.log`. Não remova locks nem apague caches ativos.
- Se a inicialização parar, veja se há uma janela de aviso ou outra execução do perfil. O arquivo instance.lock pode permanecer depois de um crash. A existência dele, sozinha, não bloqueia uma abertura.
- Se aparecer um pedido de acesso a sites, decida no próprio MTA. O launcher não concede permissões. Antes de compartilhar logs e dumps, verifique se os dados originais do cliente contêm informações privadas.
- O GTA ainda pode acessar os arquivos pessoais originais, como gta_sa.set, e o próprio Windows pode gerar dumps globais. A build não redefine esse arquivo nem reconfigura o WER da máquina. Não há garantia de equivalência total com o MTA oficial.

Consulte [BUILD_DEV.md](BUILD_DEV.md), [TEST_REPORT.md](TEST_REPORT.md) e [CHANGELOG_DEV.md](CHANGELOG_DEV.md).
