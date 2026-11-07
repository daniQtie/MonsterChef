<#
    MonsterChef - Chicken Cutting System Audit Script
    ---------------------------------------------------
    Layunin: I-scan ang Unity project para hanapin lahat ng files na may
    kinalaman sa chopping/cutting system ng chicken, at gawing isang
    malinis na Markdown report. Ang report na ito ang ipapakita mo kay
    Claude (o kay Claude Code) para makagawa ng tumpak na implementation plan.

    PAANO GAMITIN:
    1. Buksan ang PowerShell sa root ng project (C:\Users\umipi\MonsterChef)
    2. Patakbuhin: .\audit_chicken_cutting.ps1
       (Kung may execution policy error, patakbuhin muna ito sa parehong
        window: Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass)
    3. Hahanapin ang resulta sa: chicken_cutting_audit_report.md
    4. I-paste/upload mo yung .md file pabalik sa Claude
#>

$ProjectRoot = Get-Location
$ReportPath = Join-Path $ProjectRoot "chicken_cutting_audit_report.md"

# Keywords na hahanapin sa script files (case-insensitive)
$Keywords = @(
    "chop", "cut", "chicken", "ingredient", "knife", "slice",
    "dice", "mesh", "stage", "piece", "chunk", "cuttable"
)

$ScriptsPath   = Join-Path $ProjectRoot "Assets\Scripts"
$ModelsPath    = Join-Path $ProjectRoot "Assets\Models"
$ScenesPath    = Join-Path $ProjectRoot "Assets\Scenes"
$EditorPath    = Join-Path $ProjectRoot "Assets\Editor"

$report = New-Object System.Text.StringBuilder

function Add-Line($text = "") {
    [void]$report.AppendLine($text)
}

Add-Line "# MonsterChef - Chicken Cutting System Audit Report"
Add-Line "Generated: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')"
Add-Line "Project Root: $ProjectRoot"
Add-Line ""
Add-Line "---"
Add-Line ""

# ============================================================
# SECTION 1: Folder structure overview
# ============================================================
Add-Line "## 1. Folder Structure Overview"
Add-Line ""
Add-Line '```'
if (Test-Path $ScriptsPath) {
    Get-ChildItem -Path $ScriptsPath -Recurse -Filter *.cs |
        ForEach-Object { Add-Line $_.FullName.Replace("$ProjectRoot\", "") }
} else {
    Add-Line "Assets\Scripts not found at expected path."
}
Add-Line '```'
Add-Line ""

# ============================================================
# SECTION 2: Scripts matching relevant keywords
# ============================================================
Add-Line "## 2. Scripts Matching Keywords"
Add-Line "(Keywords: $($Keywords -join ', '))"
Add-Line ""

$matchedFiles = @()

if (Test-Path $ScriptsPath) {
    $allScripts = Get-ChildItem -Path $ScriptsPath -Recurse -Filter *.cs
    foreach ($file in $allScripts) {
        $nameMatch = $false
        foreach ($kw in $Keywords) {
            if ($file.Name -match $kw) { $nameMatch = $true; break }
        }

        $content = Get-Content -Path $file.FullName -Raw -ErrorAction SilentlyContinue
        $contentMatch = $false
        if ($content) {
            foreach ($kw in $Keywords) {
                if ($content -match $kw) { $contentMatch = $true; break }
            }
        }

        if ($nameMatch -or $contentMatch) {
            $matchedFiles += $file
        }
    }
}

if ($matchedFiles.Count -eq 0) {
    Add-Line "_Walang nahanap na scripts na tumutugma sa keywords._"
} else {
    foreach ($file in $matchedFiles) {
        $relPath = $file.FullName.Replace("$ProjectRoot\", "")
        Add-Line "### $relPath"
        Add-Line '```csharp'
        $content = Get-Content -Path $file.FullName -Raw -ErrorAction SilentlyContinue
        if ($content.Length -gt 6000) {
            Add-Line $content.Substring(0, 6000)
            Add-Line ""
            Add-Line "... [TRUNCATED - file is $($content.Length) characters total] ..."
        } else {
            Add-Line $content
        }
        Add-Line '```'
        Add-Line ""
    }
}

# ============================================================
# SECTION 3: Models related to chicken/ingredients
# ============================================================
Add-Line "## 3. Models Folder - Chicken/Ingredient Related Files"
Add-Line ""
Add-Line '```'
if (Test-Path $ModelsPath) {
    Get-ChildItem -Path $ModelsPath -Recurse -Include *.fbx,*.obj,*.blend,*.prefab |
        ForEach-Object { Add-Line $_.FullName.Replace("$ProjectRoot\", "") }
} else {
    Add-Line "Assets\Models not found at expected path."
}
Add-Line '```'
Add-Line ""

# ============================================================
# SECTION 4: All Prefabs anywhere in Assets related to keywords
# ============================================================
Add-Line "## 4. Prefabs Matching Keywords (anywhere in Assets)"
Add-Line ""
Add-Line '```'
$AssetsPath = Join-Path $ProjectRoot "Assets"
if (Test-Path $AssetsPath) {
    $prefabs = Get-ChildItem -Path $AssetsPath -Recurse -Filter *.prefab -ErrorAction SilentlyContinue
    foreach ($p in $prefabs) {
        foreach ($kw in $Keywords) {
            if ($p.Name -match $kw) {
                Add-Line $p.FullName.Replace("$ProjectRoot\", "")
                break
            }
        }
    }
}
Add-Line '```'
Add-Line ""

# ============================================================
# SECTION 5: Scene files that reference Chicken (text search inside .unity)
# ============================================================
Add-Line "## 5. Scenes Mentioning 'Chicken' or 'Chop'"
Add-Line ""
Add-Line '```'
if (Test-Path $ScenesPath) {
    $scenes = Get-ChildItem -Path $ScenesPath -Recurse -Filter *.unity -ErrorAction SilentlyContinue
    foreach ($s in $scenes) {
        $sceneContent = Get-Content -Path $s.FullName -Raw -ErrorAction SilentlyContinue
        if ($sceneContent -match "Chicken" -or $sceneContent -match "Chop") {
            Add-Line $s.FullName.Replace("$ProjectRoot\", "")
        }
    }
}
Add-Line '```'
Add-Line ""

# ============================================================
# SECTION 6: Editor scripts (menu tools, custom inspectors)
# ============================================================
Add-Line "## 6. Editor Scripts (Custom Tools/Inspectors)"
Add-Line ""
Add-Line '```'
if (Test-Path $EditorPath) {
    Get-ChildItem -Path $EditorPath -Recurse -Filter *.cs |
        ForEach-Object { Add-Line $_.FullName.Replace("$ProjectRoot\", "") }
} else {
    Add-Line "Assets\Editor not found at expected path."
}
Add-Line '```'
Add-Line ""

# ============================================================
# SECTION 7: ScriptableObject asset instances (.asset files) - might hold cut-stage data
# ============================================================
Add-Line "## 7. ScriptableObject / .asset Files Matching Keywords"
Add-Line ""
Add-Line '```'
if (Test-Path $AssetsPath) {
    $assetFiles = Get-ChildItem -Path $AssetsPath -Recurse -Filter *.asset -ErrorAction SilentlyContinue
    foreach ($a in $assetFiles) {
        foreach ($kw in $Keywords) {
            if ($a.Name -match $kw) {
                Add-Line $a.FullName.Replace("$ProjectRoot\", "")
                break
            }
        }
    }
}
Add-Line '```'
Add-Line ""

# ============================================================
# SECTION 8: Quick stats
# ============================================================
Add-Line "## 8. Quick Stats"
Add-Line ""
$totalScripts = if (Test-Path $ScriptsPath) { (Get-ChildItem -Path $ScriptsPath -Recurse -Filter *.cs).Count } else { 0 }
Add-Line "- Total .cs scripts in Assets/Scripts: $totalScripts"
Add-Line "- Scripts matched to chop/cut/chicken keywords: $($matchedFiles.Count)"
Add-Line ""

Add-Line "---"
Add-Line ""
Add-Line "**Susunod na hakbang:** I-upload o i-paste ang report na ito (chicken_cutting_audit_report.md) pabalik sa Claude para makagawa ng tumpak, project-specific na prompt para sa Claude Code."

# Write report to file
[System.IO.File]::WriteAllText($ReportPath, $report.ToString())

Write-Host ""
Write-Host "================================================" -ForegroundColor Green
Write-Host " Audit complete!" -ForegroundColor Green
Write-Host " Report saved to: $ReportPath" -ForegroundColor Green
Write-Host " Matched scripts found: $($matchedFiles.Count)" -ForegroundColor Green
Write-Host "================================================" -ForegroundColor Green
Write-Host ""
Write-Host "I-upload o i-paste ang nilalaman ng file na ito pabalik sa Claude." -ForegroundColor Yellow
