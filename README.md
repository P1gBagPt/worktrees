# Worktrees

Pequena app Windows (.NET WinForms) para listar e eliminar `git worktree`s de vários repositórios num só sítio.

## Requisitos

- Windows
- [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0)
- `git` no `PATH`

## Utilização

1. Abre `Worktrees.exe` (podes fixá-lo na taskbar: botão direito → *Fixar na barra de tarefas*).
2. Em **Pastas**, indica as pastas onde estão os repos, separadas por `;` (ou usa **+ Pasta**). Ficam guardadas em `roots.txt` ao lado do exe. Por defeito: `C:\Users\Daniel\Desktop\Projects`.
3. Carrega em **Atualizar** para procurar. Os repos são detetados até 4 níveis de profundidade (ignora `node_modules`, `bin`, `obj`, `dist`).
4. A grelha mostra repo, branch, nº de alterações por commitar (laranja se > 0), data do último commit e path.
   - Clica nos cabeçalhos para ordenar.
   - Usa a caixa **filtrar...** para filtrar por repo, branch ou path.
   - Duplo clique numa linha abre a pasta no Explorer.
5. Marca as worktrees a remover e carrega em **Eliminar selecionadas**. Confirma o aviso.
   - Usa `git worktree remove --force`: **alterações por commitar perdem-se**.
   - Com **apagar branch** marcado, a branch também é apagada (`git branch -D`).

A worktree principal de cada repo nunca é listada.

## Compilar

```powershell
cd src
dotnet publish -c Release
Copy-Item bin\Release\net10.0-windows\win-x64\publish\Worktrees.exe ..\ -Force
```

O ícone está em `src/app.ico`.
