# 🛠️ RotinaDISM - Gerenciador Avançado do Sistema Windows

**RotinaDISM** é um aplicativo premium de código aberto projetado para manutenção, otimização, diagnóstico e gerenciamento avançado de sistemas Windows. Desenvolvido em **WPF (Windows Presentation Foundation)** com o pacote visual **Wpf.Ui**, o aplicativo segue princípios modernos de Fluent Design e conta com uma arquitetura altamente robusta baseada em **Clean Architecture** e padrão **MVVM (Model-View-ViewModel)**.

O projeto foi planejado para técnicos de TI, administradores de sistema e entusiastas de hardware que desejam o máximo de controle sobre o sistema operacional Windows com uma interface elegante, responsiva e moderna.

---

## 🚀 Principais Funcionalidades

### 1. 📊 Painel Principal (Dashboard)
*   **Gauges de Recursos em Tempo Real**: Monitoramento instantâneo do uso de **CPU**, **RAM** e **Disco Principal** (com gráficos dinâmicos de progresso).
*   **Informações do Sistema**: Exibição detalhada do nome do computador, edição do Windows, versão exata e número de Build do sistema operacional, além de leitura de sensores de temperatura da CPU.
*   **Status de Segurança e Boot**: Acompanhamento rápido do status do Microsoft Defender, chip de criptografia TPM 2.0, Secure Boot e status do Windows Update.
*   *Lifecycle Inteligente*: Loops de monitoramento em segundo plano são interrompidos de forma limpa na troca de menus, garantindo estabilidade e uso mínimo de recursos.

### 2. 🧹 Limpeza Avançada (Cleaner)
*   Varredura inteligente de arquivos temporários, caches do sistema, logs de erro, lixeira e arquivos inúteis.
*   Opção para selecionar categorias personalizadas antes da remoção definitiva de arquivos.
*   Exibição em tempo real dos logs de progresso e estatísticas sobre o volume de bytes recuperados.

### 3. 🔧 Gerenciador DISM (Ferramentas WIM e Imagem)
*   **Verificação de Saúde (Cleanup-Image)**: Execução direta de comandos essenciais do DISM:
    *   `CheckHealth`: Varredura rápida por corrupção lógica.
    *   `ScanHealth`: Varredura profunda na integridade dos arquivos (com barra de progresso).
    *   `RestoreHealth`: Reparação automática de arquivos corrompidos buscando pacotes originais via Windows Update.
*   **Armazenamento de Componentes (WinSxS)**:
    *   Análise de uso da pasta de componentes do Windows.
    *   Limpeza de arquivos obsoletos (`Cleanup`).
    *   Redução drástica do tamanho do disco (`ResetBase`), removendo versões antigas de atualizações.
*   **💾 Captura e Backup do Sistema (Nova Funcionalidade)**:
    *   Realização de backup completo do Windows atual (`C:\`) diretamente para um arquivo de imagem WIM (`.wim`).
    *   Permite definir o nome da imagem (ex: "Windows Backup") e selecionar interativamente a pasta e o nome de destino usando diálogos nativos seguros.
    *   Exibição do progresso e saída do console DISM linha por linha durante a captura.

### 4. 🖨️ Gerenciador de Drivers
*   Listagem completa de todos os drivers PNP (Plug and Play) de terceiros instalados no sistema.
*   **Exportar / Backup**: Exportação e salvamento de drivers de terceiros em lote para uma pasta local segura.
*   **Restaurar**: Restauração automatizada de drivers a partir de um diretório de backup por meio do utilitário nativo PnP do Windows.

### 5. ⚙️ Gerenciador de Serviços
*   Listagem de serviços em execução com indicação de tipo de inicialização (Automático, Manual, Desativado) e status atual.
*   Filtro inteligente para ocultar serviços do sistema pertencentes à Microsoft, permitindo focar em aplicativos instalados pelo usuário.
*   Opção para **Iniciar** e **Parar** serviços diretamente da lista.

### 6. 📂 Gerenciador de Inicialização (Startup)
*   Painel para desabilitar ou habilitar aplicativos e atalhos executados automaticamente na inicialização do Windows ou tarefas agendadas.
*   Melhora a velocidade de boot do sistema e economiza memória de processamento inicial.

### 7. 🔄 Windows Update Manager
*   Conecta-se diretamente à API do Windows Update para pesquisar novas atualizações pendentes (KB Articles).
*   Permite selecionar e instalar atualizações pendentes de forma autônoma com progresso detalhado na tela.

### 8. 🛠️ Tweaks Avançados (Ajustes Finos)
*   Catálogo de modificações no registro para otimização de velocidade, privacidade e personalização do sistema.
*   Desativação de recursos invasivos e telemetria nativa do Windows de forma segura.

### 9. 🌐 Gerenciador de Rede
*   Ferramentas integradas para diagnóstico: **Ping** e **Traceroute** para hosts remotos.
*   Reparação de conexões: Limpeza automática do cache DNS (`Flush DNS`) e restauração da pilha de protocolos TCP/IP (`Reset Winsock`).
*   **Teste de Download**: Ferramenta de teste de velocidade de download integrada para aferir a largura de banda.

### 10. 🛡️ Segurança e Defesas
*   Controle do status da proteção em tempo real do Microsoft Defender Antivírus.
*   Gerenciamento rápido do Windows Defender Firewall de redes públicas e privadas.
*   Leitura de integridade do BitLocker e status de criptografia de volumes físicos.

### 11. 💾 Backup e Restauração
*   Criação rápida de Pontos de Restauração do Windows (System Restore).
*   Cópia de segurança manual de perfis importantes do Registro do Windows (`.reg`).

### 12. 🖥️ Monitor do Sistema
*   Gerenciador de tarefas nativo que lista processos do sistema com indicação de PID, consumo de CPU, RAM e atividade de leitura e escrita em disco.
*   Possibilidade de encerrar processos problemáticos instantaneamente.

### 13. ⌨️ Ferramentas Profissionais
*   Execução ágil de ferramentas de diagnóstico nativas com logs em tempo real:
    *   **SFC Scannow**: Verificador de arquivos de sistema.
    *   **CHKDSK C:**: Diagnóstico lógico do sistema de arquivos no disco.
*   **Terminal PowerShell Integrado**: Console com suporte a inserção de comandos para testes e diagnósticos rápidos sem sair do aplicativo.

### 14. ⚙️ Configurações Gerais
*   Escolha de idioma no aplicativo (Português, Inglês, Espanhol).
*   Troca de tema visual dinâmico (Claro, Escuro ou Automático integrado com o sistema operacional).
*   Criação de agendamentos automáticos de manutenção diretamente na base do Agendador de Tarefas do Windows.

### 15. 💎 Módulo Premium (Com Assistente de IA)
*   **Benchmarks de Hardware**: Módulos de testes de estresse e medição de desempenho para **CPU** e **Memória RAM**.
*   **IA Assistente de Diagnósticos**: Integração de IA que analisa os logs de erros coletados no Visualizador de Eventos e dados de hardware atuais do sistema, oferecendo um diagnóstico inteligente e recomendações de otimização em formato de conversação.

---

## 🏗️ Arquitetura do Projeto

O RotinaDISM foi desenvolvido sob as premissas de alta testabilidade, separação de responsabilidades e extensibilidade.

```mermaid
graph TD
    UI[RotinaDISM.UI - WPF & Wpf.Ui] --> Application[RotinaDISM.Application - ViewModels & Commands]
    Application --> Core[RotinaDISM.Core - Interfaces & Domain Models]
    Infrastructure[RotinaDISM.Infrastructure - Services & Data Access] --> Core
    UI --> Infrastructure
```

*   **RotinaDISM.Core**: Contém os modelos de domínio (ex: `SystemInfo`, `DriverInfo`, `CleanerCategory`) e as interfaces dos serviços (ex: `IDismService`, `ISystemInfoService`). Não possui dependências externas.
*   **RotinaDISM.Application**: Implementa a lógica de apresentação com ViewModels do CommunityToolkit.Mvvm, tratando transições de página e lógica assíncrona.
*   **RotinaDISM.Infrastructure**: Concentra os serviços de infraestrutura que acessam o Windows via CLI, WMI, chamadas de API nativas, COM interfaces, manipulação de registro e armazenamento em banco de dados SQLite local.
*   **RotinaDISM.UI**: Camada de interface de usuário (WPF), declarando estilos visuais, transições Fluent, ícones e referências de recursos.
*   **RotinaDISM.Tests**: Suíte de testes unitários xUnit focada em verificar comportamentos dos serviços de infraestrutura de forma isolada.

---

## 🛠️ Como Compilar e Construir

### Pré-requisitos
1.  **.NET 9.0 SDK** instalado.
2.  **WiX Toolset SDK** instalado ou configurado via pacotes de build (incluído via MSBuild no projeto `Installer`).
3.  Permissões de Administrador no Windows (exigido para a execução da maioria das APIs nativas).

### Compilação e Empacotamento
Para construir o projeto e gerar o instalador final executável `.msi`, abra um console PowerShell como Administrador na pasta raiz e execute:

```powershell
.\build_all.ps1
```

Esse script realiza de forma automatizada:
1.  Restauração dos pacotes NuGet de todos os projetos.
2.  Compilação do Core e Infrastructure.
3.  Publicação da interface de usuário em um executável autônomo otimizado (`RotinaDISM.UI.exe`).
4.  Geração do instalador MSI (`RotinaDISM.msi`) na raiz do repositório através do projeto WiX.
5.  Abertura do instalador recém-criado para validação.

---

## 📄 Licença
Este projeto é distribuído sob a licença open-source MIT. Para mais detalhes, verifique as informações nos arquivos do repositório.
