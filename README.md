# GMAPS-MONITOR
Desktop app to surveil your googlemaps pin, if some mf change it trying to ruin your life.

## Ishida Maps Monitor v3.3.0

Aplicativo desktop **Windows 7 SP1, 10 e 11, x64** (requer .NET Framework 4.8 e Chrome ou Edge instalado). Não usa nenhuma API do Google: sem chave, sem cota, sem cobrança.

### Instalação
O GitHub Actions (aba **Actions → Windows x64 build**) compila, roda os testes e gera `IshidaMapsMonitor_Setup.exe` e `IshidaMapsMonitor.exe` no artefato `IshidaMapsMonitor-Windows-x64`. O `IshidaMapsMonitor.exe` também roda sem instalar.

### Como funciona
- Cada pin é lido da sua página pública do Google Maps, aberta direto na aba "Avaliações" numa janela normal do Chrome/Edge instalado, com perfil temporário próprio, minimizada e sem tomar o foco; se a página não carregar minimizada, a janela vai para trás das outras. Ao terminar (15–60 s), a janela fecha sozinha. O Google Maps não entrega as avaliações a navegador invisível (headless).
- A leitura fica restrita ao **setor de avaliações**: distribuição 1–5★, média, total e, de cada avaliação visível, estrelas e data relativa. Nada mais da página é lido.
- Links curtos (`maps.app.goo.gl`) são seguidos só até o endereço completo do pin.
- Dados em `%LOCALAPPDATA%\Ishida Maps Monitor`. Se o setor de avaliações não aparecer, o HTML da tentativa vai para `render-falha.html` nessa pasta.

### Alarme
- **Verde**: novas avaliações confirmadas como 5★ (pela distribuição salva na referência ou pelas avaliações visíveis mais recentes).
- **Azul**: a confirmar — leitura falhou ou a nota da nova avaliação não pôde ser comprovada.
- **Vermelho**: mudança adversa confirmada — outra nota subiu, total caiu, média caiu ou avaliação nova abaixo de 5★.
- Um alerta pendente (sem reconhecer e sem salvar referência) é reavaliado a cada leitura contra a referência original.
- **Salvar status** grava a referência com a distribuição por estrelas; a partir dela a comparação é exata.

### Histórico
- v3.3.0: leitura por janela normal do Chrome (minimizada, sem foco), via porta local de leitura do próprio navegador; o modo invisível foi abandonado porque o Google Maps entrega a ele uma página sem avaliações.
- v3.2.3: leitura aceita a página também em inglês (stars/reviews/"a week ago").
- v3.2.2: o instalador encerra qualquer cópia aberta do monitor e apaga a pasta C:\Program Files\Ishida Maps Monitor inteira antes de instalar (os dados do usuário ficam).
- v3.2.1: a página é aberta direto na aba "Avaliações" (o resumo da visão geral carrega tarde demais no navegador invisível); mais tempo de carregamento.
- v3.2.0: removido todo o código, configuração e credencial de API do Google; credenciais antigas são apagadas do arquivo de configuração ao abrir.
- v3.1.0: leitura isolada ao setor de avaliações.
- v3.0.0: leitura pela página renderizada; sirene azul.
