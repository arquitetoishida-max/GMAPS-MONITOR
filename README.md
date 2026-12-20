# GMAPS-MONITOR
Desktop app to surveil your googlemaps pin, if some mf change it trying to ruin your life.

## Ishida Maps Monitor v3.1.0

Aplicativo desktop **Windows 7 SP1, 10 e 11, x64** (requer .NET Framework 4.8, TLS 1.2 e certificados atualizados). Independente de navegadores, WebView, automação web ou PowerShell em execução. A comunicação é HTTPS direto com a Places API e os dados públicos carregados pela página do Google Maps.

### Instalação
O GitHub Actions (aba **Actions → Windows x64 build**) compila o executável, roda os testes e gera `IshidaMapsMonitor_Setup.exe` e `IshidaMapsMonitor.exe` no artefato `IshidaMapsMonitor-Windows-x64`. O instalador usa por padrão `C:\Program Files\Ishida Maps Monitor` (64 bits), solicita permissão de administrador, cria atalhos e suporta desinstalação. As referências, credenciais, preferências e opção de iniciar com Windows permanecem individuais por usuário. O executável não é assinado digitalmente. O Windows 7 exige SP1 e .NET Framework 4.8 instalado previamente.

### Uso
- Configurações → Acesso Google: cadastrar a chave da **Places API (New)**. Ativar API e faturamento no projeto Google Cloud; consultas são tarifáveis conforme os campos e a franquia. Configure quotas/alertas de orçamento. Nunca grave a chave no Git.
- Cole o link e clique **Adicionar este local**. O aplicativo valida o link e consulta a identidade e o nome publicado antes de salvar; pesquisas, mapas genéricos e rotas são recusados. Place ID explícito ou CID correspondente é resolvido automaticamente; links ambíguos de estabelecimentos exigem escolha de candidato ou Place ID confirmado. A lista **Locais cadastrados** permite editar, verificar, salvar referência, copiar o link e excluir.
- Conferir leitura e clicar Salvar status. A referência não é substituída automaticamente por alterações. Falhas de consulta não são fechamento.
- Avaliações: total e nota; fotos públicas: amostra de até dez, sem guardar os nomes temporários das fotos. A alteração da amostra pode ser reordenação, e a amostra não representa toda a galeria. Para monitorar fotos de cliente e do proprietário por paginação, o local precisa ter acesso aprovado à Google Business Profile API; informar as credenciais OAuth (escopo business.manage) em Acesso Google e `accounts/ID/locations/ID` em Identificar pin. Verificar o vínculo entre o Place ID e o recurso empresarial antes de confirmar, e salvar nova referência após mudar a origem das fotos.
- Intervalo independente em Editar local; o intervalo global é o padrão dos novos pins. Próxima consulta persistida por local. O painel de alterações mostra todos os pins afetados. Verde para novas avaliações de cinco estrelas confirmadas pelo Perfil Empresarial, pela amostra pública (notas recentes correspondem ao aumento do total) pela distribuição pública de estrelas (saldo exclusivamente de cinco estrelas), ou pelo usuário, sem mudança adversa; vermelho para outros alertas e notas não confirmadas. Sirene: tamanho, raio do brilho, período de pulsação (1 s por padrão), simulação. Em repouso, a sirene permanece sempre atrás dos aplicativos. Somente a sirene passa para frente quando há um alerta ativo e pisca até reconhecimento. A sirene não recebe cliques nem foco sem Shift; mantenha Shift pressionado durante o arrasto horizontal para mudar sua posição, sempre no topo da tela. O painel tem sobreposição normal do Windows, nunca são topmost.
- Iniciar com Windows: configurável no instalador e no aplicativo; inicia recolhido. Recolher mantém as consultas, a sirene e o ícone da bandeja ativos, sem retângulo na área de trabalho; Encerrar monitor pelo menu da bandeja interrompe as consultas.
- Dados em `%LOCALAPPDATA%\Ishida Maps Monitor`. Chaves e tokens protegidos por DPAPI da conta do usuário. O aplicativo mantém referências e histórico local; não guarda imagens, textos de avaliações nem payloads brutos; registra identificadores de avaliações em hash e suas notas quando disponíveis na página pública ou pelo acesso empresarial. Antes de uso, verifique os termos do Google aplicáveis ao armazenamento de informações retornadas pela API (o Place ID é isento das restrições de cache); para uso que exija persistência histórica fora das permissões padrão, verifique a licença com Google Maps Platform.
- Não envia alterações aos pins. Não funciona com o PC desligado. Não depende de navegador nem tenta contornar os controles de acesso do serviço.

### Build local
No Windows x64 com .NET Framework 4.8, execute `powershell -File build.ps1`. Para instalador, instale Inno Setup 6.2.2 e rode `powershell -File build.ps1 -Installer`. Saída em `dist/`.

### Referências de integração
- https://developers.google.com/maps/documentation/places/web-service/place-details
- https://developers.google.com/maps/documentation/places/web-service/place-id
- https://developers.google.com/maps/documentation/places/web-service/place-photos
- https://developers.google.com/maps/documentation/places/web-service/policies
- https://developers.google.com/my-business/reference/rest/v4/accounts.locations.media.customers/list
- https://developers.google.com/my-business/reference/rest/v4/accounts.locations.media/list

### v2.2.1
- O botão **Intervalo deste local** altera somente o pin selecionado. Configurações define apenas o padrão de novos locais.
- A versão consta no título, na janela Sobre / versão e nas propriedades do executável e instalador.
- Fechar (X) ou Encerrar termina todo o monitor, cancela consultas em andamento e remove sirene e ícone da bandeja. Recolher ou minimizar continua o monitoramento. O encerramento de sessão do Windows não é bloqueado.

### v2.2.2
- Removido o retângulo de monitoramento da área de trabalho. Recolher mantém somente a sirene e o ícone da bandeja, pelo qual se abre novamente o painel.

### v2.2.3
- Quando aumenta o total de avaliações, a Places API (New) consulta adicionalmente até cinco avaliações públicas e verifica suas notas e datas contra a referência. Essa consulta usa SKU Enterprise + Atmosphere; não ocorre nos ciclos sem aumento e resultados incertos são repetidos após seis horas ou pela verificação manual. A amostra é ordenada por relevância, portanto pode não abranger as novas avaliações. Nenhum texto, autor ou ID de avaliação pública é armazenado.
- Clicar com o botão direito no local permite confirmar manualmente as cinco estrelas após conferir o Maps, somente quando o alerta se refere às avaliações, sem outras mudanças adversas ou notas inferiores detectadas.
- Alertas vermelhos de contagem pendentes podem mudar para verde após obter evidência, sem apagar o histórico. Alertas de outros problemas permanecem vermelhos.

### v2.2.4
- Consulta HTTPS anônima dos dados anunciados na página pública do pin (sem navegador, Gmail ou OAuth). Guarda a distribuição por estrela e IDs/textos em hash, notas e datas dos comentários disponíveis. A contagem por estrela é completa quando validada contra o total Places; a lista de comentários pode ser limitada pelo Google.
- Saldo de novas avaliações exclusivamente na faixa de cinco estrelas dispara verde; mudanças de outras notas, edições detectadas e outros problemas permanecem vermelhos. Não deduz a nota por média arredondada.
- Referências antigas sem distribuição são enriquecidas apenas quando total e média coincidem; alertas antigos sem evidência não são reclassificados por suposição. Se Google alterar o formato da página, a fonte é marcada indisponível e a verificação da Places API continua.

### v2.2.5
- Correção do instalador: reserva temporariamente o executável anterior em nome de arquivo exclusivo antes da extração, impedindo conflito de nome ao atualizar. Em falha ou cancelamento, restaura o executável anterior se o destino estiver livre; caso contrário, preserva a cópia. Impede instâncias simultâneas do instalador. Não altera a lógica do monitor nem os dados locais.

### v2.3.0
- Nova fonte de confirmação: Place Details com `reviews_sort=newest` (avaliações mais recentes primeiro). Quando o total aumenta, as avaliações publicadas depois da referência são conferidas; todas de 5 estrelas e em número igual ao aumento → verde. Requer a **Places API** (Place Details) ativa no projeto e liberada na restrição da chave; se negada, o motivo aparece no detalhe e as demais fontes continuam.
- Mudanças na amostra pública de fotos (reordenação ou fotos anexadas às novas avaliações) não impedem mais o verde. No Perfil Empresarial, fotos adicionadas são aceitas; removidas mantêm vermelho.
- Reavaliação retroativa: alerta vermelho pendente (sem reconhecer e sem salvar referência) é recalculado na próxima consulta contra a referência original e passa a verde se as novas avaliações forem confirmadas como 5 estrelas. Linhas de falha transitória, amostra de fotos e "nota não confirmada" não bloqueiam; outras alterações (status, nome, endereço, telefone etc.) continuam vermelhas.
- Resultados de verificações de versões anteriores não são reaproveitados; resultado incerto é refeito a cada 1 h (antes 6 h) ou pelo botão de verificação.

### v2.3.1
- Leitura da página pública **renderizada**: quando o total de avaliações aumenta (ou a distribuição não foi obtida), o monitor abre o link do pin no Chrome/Edge instalado, em modo invisível e com perfil temporário, e lê do HTML renderizado a distribuição por estrelas e os cartões de avaliação visíveis (nota e data relativa). Se todas as avaliações possivelmente posteriores à referência forem 5 estrelas e cobrirem o aumento → verde; avaliação certamente nova abaixo de 5 → vermelho.
- O detalhe do local mostra o resultado da renderização e o motivo da verificação de avaliações.

### v2.3.2
- Simular verde/vermelho mostra só a cor da simulação, mesmo com alertas reais pendentes (antes o vermelho real encobria o verde simulado).

### v3.0.0
- **Sem API do Google.** Nenhuma consulta à Places API, Perfil da Empresa ou OAuth; sem chave, sem cota, sem cobrança. Cada pin é lido da página pública do Google Maps renderizada pelo Chrome/Edge instalado (invisível, perfil temporário): nome, nota, total, distribuição por estrelas, endereço, telefone, status e avaliações visíveis.
- Novas avaliações: com distribuição salva na referência, a comparação por estrelas é exata; sem ela, valem os cartões visíveis (nota + data relativa).
- Sirene em três cores: **verde** = novas avaliações 5★ confirmadas; **azul** = a confirmar (falha de leitura, nota da nova avaliação não comprovada); **vermelho** = alteração adversa confirmada (status, nome, endereço, telefone, nota menor, avaliação abaixo de 5★, distribuição alterada). Alertas antigos só de contagem passam a azul. Botão "Simular azul".
- Diferenças de formatação entre a referência antiga (API) e a página (telefone com +55, "Brasil" no endereço, 4,9/4.9) não geram alarme. Se a página não trouxer nome ou total, o HTML vai para `render-falha.html` na pasta de dados para diagnóstico.

### v3.1.0
- Leitura isolada ao **setor de avaliações** da página (do resumo por estrelas até os cartões de avaliação): distribuição 1–5★, média, total e, de cada avaliação visível, estrelas e data. Nada mais da página é lido; nome, endereço, telefone e status ficam como na referência e não geram alarme. O nome de um pin novo vem do próprio link.
