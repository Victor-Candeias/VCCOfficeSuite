# VCC-Writer-02 — Integração progressiva do motor ProEdit

## Estado deste incremento

A VCC Writer integra o controlo `ProEdit.Word.Avalonia.WordEditorControl` 0.1.0 numa janela independente `ProEditWriterWindow`, mantendo o contrato atual do plugin com o Launcher. O controlo traz a própria ribbon, superfície paginada e funcionalidades de edição rica (implementadas pelo ProEdit).

- O separador **Base** do Writer possui a ação **Editor rico**, que abre a janela do ProEdit.
- A abertura de documentos **DOCX** pelo Writer encaminha-os agora para o motor ProEdit, sem converter o ficheiro original em texto simples.
- O editor legado Avalonia `TextBox` continua disponível para **TXT**, modelos e funcionalidades que ainda não foram migradas. Esta coexistência é temporária e intencional.
- As definições de ribbon do ProEdit são carregadas no âmbito da janela rica, sem alterar globalmente o tema do Launcher.
- O código da integração pertence integralmente a `Vcc.Office.Writer`; o Launcher mantém descoberta por DLL e não referencia o ProEdit.
- As bibliotecas do fork VCC_ProEdit são compiladas a partir do código-fonte e empacotadas com o plugin, com verificações na CI.

## Testes de aceitação

1. Construção do projeto Writer com Avalonia 12 e ProEdit 0.1.0.
2. Instanciação headless do `WordEditorControl` e carregamento dos recursos da ribbon.
3. Empacotamento autónomo das bibliotecas ProEdit.
4. Windows, Linux e macOS, testes existentes e CodeQL.

## Bloqueio inicial confirmado pela CI (29/11/2026)

A execução [#46312230274](https://github.com/Victor-Candeias/VCCOfficeSuite/actions/runs/46312230274) **não passou o restore NuGet** ao introduzir `ProEdit.Word.Avalonia` 0.1.0:

- `NU1101`: dependência transitiva `ProEdit.Collaboration.Editor` não está publicada em `nuget.org`.
- `NU1902`: `OpenMcdf` 3.1.0 com avisos de segurança moderados.
- `NU1902/NU1903`: `System.Security.Cryptography.Pkcs` 8.0.1 com avisos moderados/altos.

**Decisão:** esta integração permanece em PR draft. Não desativar NuGetAudit, não suprimir vulnerabilidades e não fazer merge enquanto estes problemas não forem resolvidos por uma versão segura e restaurável do ProEdit ou por uma alternativa de fonte auditada. O `main` conserva o Writer legado operacional.

Os testes de execução, edição e fidelidade DOCX **não foram executados**: a compilação foi bloqueada na fase anterior de restauro.

## Resolução com o fork VCC_ProEdit (29/11/2026)

A dependência NuGet de ProEdit 0.1.0 foi substituída por uma referência direta a `external/VCC_ProEdit/src/ProEdit.Word.Avalonia/ProEdit.Word.Avalonia.csproj`.

- Fork: [Victor-Candeias/VCC_ProEdit](https://github.com/Victor-Candeias/VCC_ProEdit).
- Revisão fixa: `74d4653622900d65bf2caa5ae6da3a15398cf8d3` (branch de correção, [PR #1](https://github.com/Victor-Candeias/VCC_ProEdit/pull/1)).
- Executar `python scripts/prepare-proedit.py` **antes** de `dotnet restore`; este script faz o checkout de uma revisão fixa e valida os ficheiros necessários.
- O diretório `external/VCC_ProEdit` é gerado localmente e ignorado pelo Git; alterações locais não são descartadas.
- Os workflows de build Windows/Linux/macOS, release e CodeQL preparam automaticamente o fork antes do restauro.
- O fork atualiza `OpenMcdf` para 3.1.4, `System.Security.Cryptography.Pkcs` para 10.0.13 e Avalonia para 12.1.6.
- Os projetos internos do fork são resolvidos via `ProjectReference`; assim o `ProEdit.Collaboration.Editor` deixa de ser procurado em `nuget.org`.

Esta mudança **remove a causa do NU1101**, mas não dispensa os testes de compilação, auditoria, execução, fidelidade DOCX e empacotamento. Não integrar no `main` enquanto os testes em curso não tiverem resultado satisfatório.

### Executar localmente

```bash
python scripts/prepare-proedit.py
dotnet restore VCC.Office.Avalonia.sln
dotnet build VCC.Office.Avalonia.sln -c Release --no-restore
```

## Próxima etapa obrigatória antes da migração total

Este incremento **não certifica** fidelidade integral de DOCX, Undo/Redo em todos os cenários ou todas as operações de ficheiro. Para substituir definitivamente o editor legado:

- Verificar escrita, seleção, negrito, itálico e sublinhado no controlo, com regressão headless/desktop.
- Testar **DOCX abrir → editar → guardar → reabrir**, incluindo estilos mistos, tabelas e imagens.
- Testar perfis de página, quebras, desempenho e memória com documentos longos.
- Implementar a ligação da ribbon VCC aos comandos do ProEdit, removendo duplicação de comandos.
- Validar importação/edição de TXT, criação de modelos e guardas contra substituição ou perda de documento.
- Confirmar comportamento da janela em Windows/Linux/macOS reais, não apenas no ambiente headless da CI.

Não alterar automaticamente um DOCX via exportador antigo enquanto estes testes não estiverem completos. A migração total só deve ocorrer com fidelidade comprovada.
