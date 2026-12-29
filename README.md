# Dossiê Pronto

Programa para Windows que junta todos os documentos de um cliente em **um PDF só, já na ordem certa**.

Em vez de abrir, ordenar e juntar arquivo por arquivo, você escolhe o cliente e clica em **Juntar dossiê**. Os documentos originais não são alterados nem apagados.

## Como instalar

1. Baixe o [Instalar Dossie Pronto.exe](https://github.com/Victordevcarlos/dossie-pronto/raw/main/Instalar%20Dossie%20Pronto.exe).
2. Abra o arquivo e confirme a instalação. Ele cria um atalho na Área de Trabalho e no menu Iniciar.

O computador precisa ter o **Filee** instalado, porque é ele que junta os PDFs. O instalador não tem assinatura digital, então o Windows pode mostrar um aviso ao abrir.

Para atualizar, clique em **Atualizar agora** quando o aviso aparecer, ou abra o instalador novo. Ele fecha o programa sozinho.

## Como usar

1. Na primeira vez, clique em **Pastas...** e adicione a pasta onde ficam os clientes. Pode ser uma pasta da rede.
2. Pesquise pelo nome do cliente ou do corretor.
   Se criou uma pasta de cliente agora e ela não aparece, clique em **Atualizar lista** (ou aperte F5).
3. Confira a lista de documentos à direita. Desmarque o que não deve entrar.
4. Clique em **Juntar dossiê**.

O PDF fica na pasta do cliente, com o nome `NOME DO CLIENTE - DOSSIE.pdf`. Se já existir um dossiê, o novo entra no lugar dele.

Para fazer vários de uma vez, marque os clientes na lista ou use **Juntar todos**. Também dá para arrastar a pasta do cliente para a janela.

## Como mudar o cliente de pasta

Selecione o cliente e clique em **Mandar para conforme**. A pasta dele vai para a `01- CONFORME` do mesmo mês, sem precisar arrastar.

- Para mandar vários de uma vez, marque os clientes antes de clicar.
- **Mover para...** mostra as outras pastas do mês, como `02 - SEM ANDAMENTO`, e a opção de voltar para a pasta do mês.
- Se já existir um cliente com o mesmo nome no destino, nada é movido.

O programa reconhece como situação as pastas que começam com número (`01 conforme`, `02 - SEM ANDAMENTO`). As pastas de mês, como `12 - DEZEMBRO`, não contam.

## Como comprimir documentos

- **No programa:** clique com o botão direito em um documento e escolha **Comprimir PDF**, ou em um cliente e escolha **Comprimir dossiê**.
- **No Windows:** clique com o botão direito em qualquer PDF e escolha **Comprimir PDF**. No Windows 11, fica em **Mostrar mais opções**. Para aparecer logo no primeiro menu, clique em **Pôr o Comprimir PDF no menu do botão direito**, na parte de baixo do programa. O Windows pede autorização de administrador uma vez por computador.

Também funciona com **foto, Word, Excel, PowerPoint e texto**: a opção se chama **Transformar em PDF comprimido**. Word, Excel e PowerPoint precisam do Office ou do LibreOffice no computador.

No Windows, uma janelinha no canto da tela mostra o andamento e tem o botão **Cancelar**. O **X** só esconde a janelinha: a compressão continua.

O original não muda. O arquivo menor fica ao lado, como `NOME - comprimido.pdf` (ou `NOME (jpg) - comprimido.pdf`, quando não era PDF), e o dossiê passa a usar só ele. Se o original for trocado depois, o programa avisa para comprimir de novo. Ao juntar o dossiê outra vez, o dossiê comprimido antigo é apagado. A compressão reduz a qualidade das imagens, então confira se o documento continua legível.

## Como organizar a pasta do cliente

```
FULANO e SICRANA - Corretor
├── COMPRADOR
├── FORMULARIOS
├── IMOVEL
├── VENDEDOR
└── EXTRATOS   (opcional)
```

## Ordem dos documentos

O programa reconhece cada documento **pelo nome do arquivo**. Por isso, use nomes como `CNH FULANO.pdf` ou `MATRICULA.pdf`.

| Parte | Ordem |
|---|---|
| 1. Comprador | Identidade e certidão de cada comprador, dependentes, renda, endereço |
| 2. Formulários | Cadastro, conta, MO/DAMP/MIP, declarações, carta, simulação |
| 3. Imóvel | Matrícula, alvará, ART, habite-se, SCPO/CNO, projeto e declarações, laudo, seguro |
| 4. Vendedor | Identidade, certidão, documentos da empresa, conta, procuração |
| 5. Extratos | Por pessoa, banco e mês (ex.: `10 - FULANO NUBANK.pdf`) |

Documentos com nome não reconhecido entram no fim da parte deles.

## O que ele confere

- Se existe `X - assinado.pdf`, o `X.pdf` sem assinatura fica de fora.
- Avisa quando o nome indica documento vencido, errado, sem nome ou sem assinatura, e simulação antiga.
- Mostra quais partes estão vazias.
- Se um arquivo estiver corrompido ou com senha, diz qual é.

O programa olha só o nome dos arquivos. Ele **não lê o conteúdo**, então a conferência dos documentos continua sendo de quem monta o processo.

## Problemas comuns

| Mensagem | O que fazer |
|---|---|
| Método não encontrado: `System.String.Trim(Char)` | É a versão 1.4.2. Instale a 1.4.3 |
| Não encontrei o Filee instalado | Instale o Filee e tente de novo |
| Não consegui salvar na pasta do cliente | Feche o dossiê, se estiver aberto em algum computador |
| Sem acesso a uma pasta | Veja se o outro computador da rede está ligado |

## Privacidade

O dossiê é montado no próprio computador e o programa não envia documentos para a internet. Ele só acessa o GitHub para procurar versão nova.

**Este repositório é público: não coloque aqui documentos, prints ou nomes de clientes.**

## Para quem mexe no código

Veja o [LEIA-ME.md](LEIA-ME.md).
