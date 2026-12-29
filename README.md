# Wallpaper Trade

Aplicativo Android que troca automaticamente o papel de parede da tela inicial e/ou da tela de bloqueio **sempre que a tela é desligada**, usando uma coleção de imagens escolhida pelo próprio usuário.

> **Status:** projeto concluído. ✅ O objetivo foi alcançado: o app troca o papel de parede automaticamente a cada vez que a tela é desligada, do jeito que eu queria. Não está previsto continuar o desenvolvimento.
>

## Baixar o app (APK)

**[⬇️ Baixar a versão mais recente (WallpaperTrade.apk)](https://github.com/D19go/WallpaperTrade/releases/download/latest/WallpaperTrade.apk)** · [Todas as versões](https://github.com/D19go/WallpaperTrade/releases)

Abra o arquivo no celular e, se o Android pedir, permita a instalação de apps de fontes desconhecidas para o navegador ou gerenciador de arquivos usado. O APK é gerado automaticamente pelo GitHub Actions a cada atualização da `main`.

<details>
<summary>Para quem mantém o projeto (versões fixas e assinatura)</summary>

- **Versão fixa:** `git tag v1.0.0 && git push origin v1.0.0` cria uma release `v1.0.0` com o APK.
- **Assinatura:** para o APK ser assinado com a sua keystore (e atualizar o app instalado sem desinstalar), cadastre em *Settings → Secrets and variables → Actions*:
  - `ANDROID_KEYSTORE_BASE64`: o arquivo `.keystore` em base64. No PowerShell: `[Convert]::ToBase64String([IO.File]::ReadAllBytes("caminho\wallpaperTrade.keystore"))`
  - `ANDROID_KEYSTORE_PASSWORD`: senha da keystore
  - `ANDROID_KEY_ALIAS` (opcional, padrão `wallpapertrade`) e `ANDROID_KEY_PASSWORD` (opcional, padrão igual à senha da keystore)
- **Sem esses segredos**, o APK é assinado com uma chave de depuração temporária: instala normalmente, mas, a cada nova versão, é preciso desinstalar a anterior antes.
- Os arquivos `.keystore` ficam fora do repositório (`.gitignore`); nunca os envie ao GitHub.

</details>

## Funcionalidades

- Seleção de várias imagens de uma vez pela galeria (JPG, PNG, WebP).
- **Reordenar fotos arrastando**: segure uma foto da galeria e arraste para outra posição; a ordem vale para a troca sequencial.
- **Barra lateral própria** (ícone no canto superior direito para trocar de tela): alça na borda que abre um painel com atalhos para apps, jogos e funções (trocar papel de parede, lanterna, configurações, links). Personalizável: lado, cor/transparência/tamanho da alça, cor ou imagem de fundo do painel, fundo (cor ou imagem) e formato dos ícones, e ordem dos atalhos. Usa a permissão "Exibir sobre outros apps".
- **Listas separadas** para a tela inicial e para a tela de bloqueio.
- Dois modos de troca: **sequencial** ou **aleatório** (no aleatório, a imagem atual não se repete em seguida).
- Escolha do destino da troca: tela inicial, tela de bloqueio ou ambas.
- **Troca automática ao desligar a tela**, por meio de um serviço em primeiro plano que escuta o evento de tela desligada.
- O serviço é **reiniciado após o boot do aparelho** e após a atualização do app.
- Botão de **troca manual**.
- **Detecção de imagens duplicadas** por hash SHA-256 (a duplicada é ignorada e o app informa quantas foram descartadas).
- Galeria com miniaturas (decodificação com redução de amostragem para economizar memória) e exclusão individual.
- **Tema do app**: Sistema (segue o aparelho), Claro ou Escuro, escolhido na tela principal e lembrado entre aberturas.
- Persistência das configurações e das listas com `SharedPreferences`; as imagens são copiadas para o armazenamento privado do app.
- Tentativas repetidas e *wake lock* parcial para concluir a troca mesmo com a tela desligada.
- Solicitação de isenção da otimização de bateria ao ativar a troca automática.
- **Orientação EXIF respeitada** (fotos de câmera não ficam de lado) e papel de parede recortado no centro, na proporção da tela, sem esticar a imagem.

## Tecnologias

- C# com **.NET para Android** (`net10.0-android`)
- APIs do Android: `WallpaperManager`, Foreground Service, `BroadcastReceiver`, `SharedPreferences`, `MediaStore`, `PowerManager`
- Layouts em XML

## Estrutura do projeto

| Arquivo | Responsabilidade |
|---|---|
| `MainActivity.cs` | Interface: seleção de imagens, galeria, opções de modo/destino e chave da troca automática |
| `WallpaperChangerService.cs` | Regras de negócio: listas de imagens, próximo índice (sequencial/aleatório), deduplicação, aplicação do wallpaper |
| `WallpaperMonitorService.cs` | Serviço em primeiro plano e receiver do evento de tela desligada |
| `BootReceiver.cs` | Reinicia o serviço após boot e após atualização do app |
| `ThemeManager.cs` | Tema do app (Sistema/Claro/Escuro): salva a escolha e força o modo noturno no contexto da Activity |
| `Resources/values/themes.xml`, `Resources/values-night/themes.xml` | `AppTheme` nas variantes clara e escura |
| `AndroidManifest.xml` | Permissões e declaração do serviço |
| `Resources/layout/activity_main.xml` | Layout da tela principal |
| `SidePanelService.cs`, `SidePanelActivity.cs`, `PanelSettings.cs` | Barra lateral própria: janela sobre as outras telas (alça + painel), tela de configuração e armazenamento das opções |
| `ScreenActivity.cs` | Base das telas: tema e ícone no canto superior direito para trocar de tela |
| `ImageHelper.cs` | Leitura de imagens: orientação EXIF, miniaturas e preparo do papel de parede (recorte na proporção da tela) |

## Permissões

| Permissão | Para que serve |
|---|---|
| `SET_WALLPAPER` | Alterar o papel de parede |
| `FOREGROUND_SERVICE` / `FOREGROUND_SERVICE_SPECIAL_USE` | Manter o monitoramento da tela ativo |
| `RECEIVE_BOOT_COMPLETED` | Reativar a troca automática após reiniciar |
| `WAKE_LOCK` | Concluir a troca com a tela desligada |
| `REQUEST_IGNORE_BATTERY_OPTIMIZATIONS` | Pedir ao usuário que o app não seja suspenso pela economia de bateria |

## Como executar

1. Instale o Visual Studio com a carga de trabalho de desenvolvimento **.NET para Android**.
2. Clone o repositório e abra `wallpaperTrade.slnx`.
3. Conecte um aparelho Android (ou use um emulador) e execute o projeto.

## Limitações conhecidas

- GIFs não são suportados (são usados como imagem parada, se forem importados).
- A barra lateral própria não muda a barra nativa da Samsung (Edge panel) nem os ícones de outros apps: isso é feito pelo sistema (ver a tela "Barra lateral" do app).
- A barra lateral depende da permissão "Exibir sobre outros apps" e de um serviço em primeiro plano; o sistema pode limitá-la com economia de bateria agressiva.

## Autor

**Diogo da Silva Costa** — [GitHub](https://github.com/D19go)
