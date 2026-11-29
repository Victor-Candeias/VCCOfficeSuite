# VCC-Writer-02 — Integração progressiva do motor ProEdit

## Estado deste incremento

A VCC Writer integra o controlo `ProEdit.Word.Avalonia.WordEditorControl` 0.1.0 numa janela independente `ProEditWriterWindow`, mantendo o contrato atual do plugin com o Launcher. O controlo traz a própria ribbon, superfície paginada e funcionalidades de edição rica (implementadas pelo ProEdit).

- O separador **Base** do Writer possui a ação **Editor rico**, que abre a janela do ProEdit.
- A abertura de documentos **DOCX** pelo Writer encaminha-os agora para o motor ProEdit, sem converter o ficheiro original em texto simples.
- O editor legado Avalonia `TextBox` continua disponível para **TXT**, modelos e funcionalidades que ainda não foram migradas. Esta coexistência é temporária e intencional.
- As definições de ribbon do ProEdit são carregadas no âmbito da janela rica, sem alterar globalmente o tema do Launcher.
- O código da integração pertence integralmente a `Vcc.Office.Writer`; o Launcher mantém descoberta por DLL e não referencia o ProEdit.
- As bibliotecas ProEdit 0.1.0 são empacotadas com o plugin e verificadas na CI.

## Testes de aceitação

1. Construção do projeto Writer com Avalonia 12 e ProEdit 0.1.0.
2. Instanciação headless do `WordEditorControl` e carregamento dos recursos da ribbon.
3. Empacotamento autónomo das bibliotecas ProEdit.
4. Windows, Linux e macOS, testes existentes e CodeQL.

## Bloqueio confirmado pela CI (29/11/2026)

A execução [#46312230274](https://github.com/Victor-Candeias/VCCOfficeSuite/actions/runs/46312230274) **não passou o restore NuGet** ao introduzir `ProEdit.Word.Avalonia` 0.1.0:

- `NU1101`: dependência transitiva `ProEdit.Collaboration.Editor` não está publicada em `nuget.org`.
- `NU1902`: `OpenMcdf` 3.1.0 com avisos de segurança moderados.
- `NU1902/NU1903`: `System.Security.Cryptography.Pkcs` 8.0.1 com avisos moderados/altos.

**Decisão:** esta integração permanece em PR draft. Não desativar NuGetAudit, não suprimir vulnerabilidades e não fazer merge enquanto estes problemas não forem resolvidos por uma versão segura e restaurável do ProEdit ou por uma alternativa de fonte auditada. O `main` conserva o Writer legado operacional.

Os testes de execução, edição e fidelidade DOCX **não foram executados**: a compilação foi bloqueada na fase anterior de restauro.

## Próxima etapa obrigatória antes da migração total

Este incremento **não certifica** fidelidade integral de DOCX, Undo/Redo em todos os cenários ou todas as operações de ficheiro. Para substituir definitivamente o editor legado:

- Verificar escrita, seleção, negrito, itálico e sublinhado no controlo, com regressão headless/desktop.
- Testar **DOCX abrir → editar → guardar → reabrir**, incluindo estilos mistos, tabelas e imagens.
- Testar perfis de página, quebras, desempenho e memória com documentos longos.
- Implementar a ligação da ribbon VCC aos comandos do ProEdit, removendo duplicação de comandos.
- Validar importação/edição de TXT, criação de modelos e guardas contra substituição ou perda de documento.
- Confirmar comportamento da janela em Windows/Linux/macOS reais, não apenas no ambiente headless da CI.

Não alterar automaticamente um DOCX via exportador antigo enquanto estes testes não estiverem completos. A migração total só deve ocorrer com fidelidade comprovada.
