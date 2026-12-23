# Brisa

**Um feed realmente seu. Focado nos conteúdos que você se inscreveu pra assistir.**

Um jeito calmo de assistir YouTube no Mac.

![O Brisa aberto nas Inscrições: grade com os vídeos mais novos dos canais assinados](docs/inscricoes.png)

O Brisa é um app nativo do macOS que abre o YouTube numa janela limpa, no estilo dos apps da Apple: a página inicial é o feed das suas inscrições, os Shorts não aparecem e o vídeo ganha espaço. No macOS 26, a barra de cima usa o Liquid Glass do sistema.

> O Brisa não é afiliado ao YouTube nem ao Google. YouTube é marca do Google LLC. O app mostra o site do YouTube, com a sua conta, dentro de uma janela própria.

## O que ele faz

- **Seu feed primeiro.** O app já abre nos vídeos dos canais que você assina, em ordem de data, do mais novo pro mais antigo, sem a seção "Mais relevantes" no meio.
- **Sem Shorts.** Eles somem das listas, das buscas e dos canais. Link de Short abre como vídeo normal.
- **Abas na barra de cima:** Inscrições, Assistir mais tarde, Indicações (a página inicial do YouTube), Histórico, Playlists, Canais e Música. Dá pra esconder as que você não usa.
- **YouTube Music numa aba.** A aba Música abre o YouTube Music com a mesma conta, já logado. A música continua tocando enquanto você navega pelas outras abas, e a busca da barra procura no Music quando ele está aberto.
- **Página do vídeo arejada:** player de borda a borda, no formato do vídeo, com descrição e comentários embaixo e as recomendações ao lado. As recomendações podem ser desligadas, pra ficar só o player e os comentários.
- **Modo cinema** (⌘⇧C): só o vídeo na janela, com controles em vidro que somem sozinhos.
- **Grade que se adapta à janela:** de 1 a 6 colunas, conforme a largura.
- **Tema claro e escuro**, e **zoom da interface** com ⌘+ e ⌘−.
- **Português, inglês e espanhol.** O app segue o idioma do Mac. Nos ajustes dá pra escolher outro, e aí os botões do YouTube e do YouTube Music mudam junto.
- **Pré-carregamento das abas** (opcional): as abas carregam por trás e a troca fica instantânea. Cada aba carregada usa uns 400 a 650 MB de memória, por isso vem desligado.
- **Sua conta fica no seu Mac.** O login é feito com a sua conta do Google, dentro do app, e fica salvo só no seu computador. O Brisa não coleta nem envia dado nenhum.

## Instalar

Precisa de macOS 13 (Ventura) ou mais novo. Funciona em Mac com chip Apple e com Intel.

### Pelo Homebrew

```bash
brew tap pinhoco/brisa
brew trust --cask pinhoco/brisa/brisa
brew install --cask brisa
```

O segundo comando diz ao Homebrew que você confia na receita do Brisa (o Homebrew pede isso pra receita que não é da lista oficial dele). Pra atualizar depois: `brew upgrade --cask brisa`. Na primeira abertura vale o mesmo aviso do macOS explicado abaixo.

### Baixar o app pronto

1. Baixe o `Brisa-<versão>.zip` na página de [versões](../../releases).
2. Abra o zip e arraste o **Brisa** pra pasta **Aplicativos**.
3. Na primeira vez, o macOS avisa que o app é de um desenvolvedor não identificado (o app não tem a assinatura paga da Apple). Pra liberar: tente abrir o app uma vez, depois vá em **Ajustes do Sistema > Privacidade e Segurança** e clique em **Abrir Mesmo Assim**.

Se preferir pelo Terminal:

```bash
xattr -dr com.apple.quarantine /Applications/Brisa.app
```

### Montar a partir do código

Precisa das ferramentas de linha de comando do Xcode (`xcode-select --install`).

```bash
git clone https://github.com/pinhoco/Brisa.git
cd Brisa
./montar.sh
```

O app é montado, instalado em `/Applications` e aberto. App montado no próprio Mac não passa pelo aviso do macOS.

## Windows

A pasta [`windows/`](windows) tem a versão para Windows 10 e 11: um app nativo em C# (WinForms) com o WebView2, o motor do Edge que já vem no Windows. Não usa Electron. O `estilo.css` e o `tela.js` são os mesmos da versão Mac, sem mudança.

- **Precisa de:** [.NET Desktop Runtime 10](https://dotnet.microsoft.com/download/dotnet/10.0) (`winget install Microsoft.DotNet.DesktopRuntime.10`). O WebView2 Runtime já vem no Windows 11.
- **Montar:** com o .NET SDK 10, rode `.\windows\montar.ps1`. Ele monta e abre. Com `-Pacote`, gera os `.zip` para x64 e ARM64 em `windows\dist\`.
- **Atalhos:** os mesmos da tabela abaixo, com Ctrl no lugar do ⌘. Tela cheia é F11.
- **Memória:** o app em si usa uns 25 MB. As abas de trás ficam congeladas (sem JavaScript nem CPU) e com memória mínima até voltarem à vista, menos a Música, que continua tocando.
- **Dados:** login, cookies e ajustes ficam em `%LOCALAPPDATA%\Brisa`.
- **Ainda não tem:** pré-carregamento das abas e instalador.

## Atalhos

| Atalho | O que faz |
|---|---|
| ⌘1 a ⌘7 | Abre as abas, na ordem da barra |
| ⌘F ou ⌘L | Busca |
| ⌘[ e ⌘] | Voltar e avançar |
| ⌘R | Recarregar |
| ⌘⇧C | Modo cinema |
| ⌘+ ⌘− ⌘0 | Aumentar, diminuir e voltar o tamanho da interface |
| ⌃⌘F | Tela cheia |

No modo cinema: espaço pausa, ← e → pulam 10 segundos, Esc sai e clique duplo põe em tela cheia.

## Ajustes

No botão da sua foto, no canto direito da barra, ficam os **Ajustes do app**: abas na barra, tema, idioma, recomendações ao lado dos comentários, tamanho da interface e pré-carregamento das abas.

## Como é feito (pra quem quer mexer)

- `fonte/main.swift`: a janela, a barra de cima, os menus, uma página por aba e o pré-carregamento.
- `fonte/Textos.swift`: os textos do app em português, inglês e espanhol. Pra traduzir pra outro idioma, é só acrescentar uma coluna.
- `web/estilo.css`: o visual que vai por cima do YouTube.
- `web/tela.js`: as regras dentro da página (sem Shorts, modo teatro, modo cinema, troca de tema).
- `montar.sh`: compila pra Intel e Apple Silicon e instala. Com `--pacote`, gera o `.zip` em `dist/`.
- `homebrew.sh`: depois de publicar uma versão, atualiza a receita do Homebrew (repositório `homebrew-brisa`).

O YouTube muda o site de tempos em tempos. Quando algo quebrar, quase sempre o conserto é no `estilo.css` ou no `tela.js`.

Pra testar sem mexer na tela, abra o app com `open --env YT_DEPURAR=<pasta> /Applications/Brisa.app`. Nessa pasta, um `comando.js` roda na página e a resposta vai pra `resultado.txt`, um arquivo vazio `foto` vira `foto.png` da página, e `ir.txt` abre o endereço escrito nele.

## Licença

[MIT](LICENSE). Use, copie e modifique à vontade.

---

### In English

Brisa (Portuguese for "breeze") is a calm, minimal, native macOS app for watching YouTube, with a YouTube Music tab. A feed that's truly yours, focused on the channels you subscribed to: it opens on your Subscriptions feed, hides Shorts, gives videos a clean edge-to-edge player and uses the system's Liquid Glass toolbar on macOS 26. Available in English, Portuguese and Spanish: it follows your Mac's language, and you can pick another one in the app settings (YouTube's own buttons switch too). Your Google login stays on your Mac; the app collects nothing. Requires macOS 13 or later (Apple Silicon and Intel). Install it with Homebrew (`brew tap pinhoco/brisa`, `brew trust --cask pinhoco/brisa/brisa`, `brew install --cask brisa`), download the zip from Releases, or build it with `./montar.sh`. Not affiliated with YouTube or Google. MIT license.
