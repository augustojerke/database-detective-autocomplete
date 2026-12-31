# Database Detective Autocomplete

Autocompletar de tabelas e colunas para o editor de SQL do [Database Detective: Minor Crimes Division](https://store.steampowered.com/app/3950130/).

*English: [see below](#english).*

![Lista de colunas aberta no editor de SQL do jogo](screenshot.jpg)

## Instalar (Windows)

1. Baixe o arquivo `DatabaseDetective-Autocomplete-x.y.z.zip` na página de **Releases**.
2. Na Steam, clique com o botão direito no jogo e escolha **Gerenciar > Explorar arquivos locais**.
3. Extraia o conteúdo do zip nessa pasta, a mesma do `copOS.exe`.
4. Abra o jogo normalmente.

**Já usa outro mod com BepInEx 5?** Baixe o `DatabaseDetective-Autocomplete-x.y.z-plugin-only.zip` e extraia no mesmo lugar.

## Usar

Comece a digitar o nome de uma tabela ou coluna e a lista aparece embaixo.

| Tecla | O que faz |
|---|---|
| `↑` `↓` ou mouse | Escolhe a sugestão |
| `Tab` ou `Enter` | Completa |
| `Esc` | Fecha a lista |

- Depois de `FROM` e `JOIN`, aparecem só tabelas.
- Se a consulta já tem um `FROM`, aparecem só as colunas das tabelas usadas nela.
- Apelidos funcionam: em `FROM customers c`, digite `c.` para ver as colunas.
- Com duas letras ou mais, também procura no meio do nome: `na` encontra `first_name`.
- Só aparecem tabelas que você já tem no jogo. Nada escondido é revelado.

## Configurar

Depois de abrir o jogo uma vez, edite `BepInEx\config\databasedetective.autocomplete.cfg`:

| Opção | Padrão | Significado |
|---|---|---|
| `MinChars` | `1` | Letras digitadas antes de a lista abrir |
| `MaxRows` | `8` | Linhas visíveis na lista |
| `AcceptWithEnter` | `true` | `Enter` também completa a palavra |

## Desinstalar

Apague `BepInEx\plugins\DatabaseDetective.Autocomplete.dll`. Se não usa outros mods, apague também a pasta `BepInEx` e os arquivos `winhttp.dll`, `doorstop_config.ini` e `.doorstop_version`.

O mod não altera os arquivos originais do jogo.

## Compatibilidade

Testado no Windows com o jogo na versão 1.16 (build 26828618 da Steam, Unity 6000.5.5f1) e BepInEx 5.4.23.5. Uma atualização do jogo pode exigir uma versão nova do mod.

Se algo der errado, abra uma issue e anexe o arquivo `BepInEx\LogOutput.log`.

## Compilar

Você precisa do jogo instalado, do [SDK do .NET](https://dotnet.microsoft.com/download) 8 ou mais novo e do `BepInEx_win_x64_5.4.23.5.zip`, disponível nas [releases do BepInEx](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5).

```powershell
dotnet run --project tests
.\build.ps1 -BepInExZip C:\caminho\BepInEx_win_x64_5.4.23.5.zip
```

Os zips ficam em `dist`. Se o jogo estiver em outra pasta, use também `-GameDir`.

## English

Table and column autocomplete for the SQL editor in Database Detective: Minor Crimes Division.

**Install (Windows):** download `DatabaseDetective-Autocomplete-x.y.z.zip` from **Releases** and extract it into the game folder, next to `copOS.exe`. If you already use BepInEx 5, get the `plugin-only` zip instead.

**Use:** start typing a table or column name. Pick with the arrow keys or the mouse, accept with `Tab` or `Enter`, close with `Esc`. Aliases work too: type `c.` after `FROM customers c`. Only tables you already have in the game are listed.

**Uninstall:** delete `BepInEx\plugins\DatabaseDetective.Autocomplete.dll`.

## Licença

Código sob a licença [MIT](LICENSE). O pacote completo inclui o BepInEx; veja [THIRD_PARTY.md](THIRD_PARTY.md).

Este é um mod não oficial, sem ligação com o desenvolvedor do jogo. Nenhum arquivo do jogo é distribuído aqui.
