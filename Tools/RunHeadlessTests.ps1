$ErrorActionPreference = "Stop"
$projectRoot = Split-Path -Parent $PSScriptRoot
Push-Location $projectRoot

try {
    $sdkDir = Get-ChildItem "C:\Program Files\dotnet\sdk" | Sort-Object Name -Descending | Select-Object -First 1
    $csc = Join-Path $sdkDir.FullName "Roslyn\bincore\csc.dll"
    $refPack = Get-ChildItem "C:\Program Files\dotnet\packs\Microsoft.NETCore.App.Ref" | Sort-Object Name -Descending | Select-Object -First 1
    $netRefFolder = Get-ChildItem (Join-Path $refPack.FullName "ref") | Select-Object -First 1
    $tfm = $netRefFolder.Name

    $outDir = Join-Path $projectRoot "Temp\HeadlessTests"
    if (-not (Test-Path $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }

    $bclRefs = Get-ChildItem "$($netRefFolder.FullName)\*.dll" | ForEach-Object { "-r:`"$($_.FullName)`"" }

    Write-Host "=== [1/2] Bien dich Core.dll (Kiem toan 0 UnityEngine) ===" -ForegroundColor Cyan
    $coreFiles = Get-ChildItem "Assets\Scripts\Core" -Recurse -Filter "*.cs" | ForEach-Object { "`"$($_.FullName)`"" }
    $coreRsp = Join-Path $outDir "core.rsp"
    @("-target:library", "-out:`"$outDir\Core.dll`"", "-langversion:latest", "-nologo") + $bclRefs + $coreFiles | Set-Content -Path $coreRsp -Encoding UTF8
    & dotnet $csc "@$coreRsp"
    if ($LASTEXITCODE -ne 0) { throw "Core.dll compilation failed!" }
    Write-Host "PASS: Core.dll bien dich sach 100% khong phu thuoc UnityEngine!" -ForegroundColor Green

    Write-Host "=== [2/2] Chay toan bo Headless Unit & Scientific Tests ===" -ForegroundColor Cyan
    $nunitDll = (Get-ChildItem "Library\PackageCache" -Recurse -Filter "nunit.framework.dll" | Select-Object -First 1).FullName
    Copy-Item $nunitDll "$outDir\nunit.framework.dll" -Force

    $hostCs = Join-Path $outDir "HeadlessRunnerProgram.cs"
    @"
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public static class HeadlessRunnerProgram
{
    public static int Main()
    {
        var asm = Assembly.GetExecutingAssembly();
        var fixtures = asm.GetTypes()
            .Where(t => t.GetMethods().Any(m => m.GetCustomAttributes(typeof(TestAttribute), true).Length > 0))
            .OrderBy(t => t.Name);

        int pass = 0, fail = 0;
        foreach (var fix in fixtures)
        {
            Console.WriteLine($"[{fix.Name}]");
            foreach (var m in fix.GetMethods().Where(x => x.GetCustomAttributes(typeof(TestAttribute), true).Length > 0).OrderBy(x => x.Name))
            {
                var inst = Activator.CreateInstance(fix);
                try
                {
                    m.Invoke(inst, null);
                    pass++;
                    Console.WriteLine($"  PASS  {m.Name}");
                }
                catch (TargetInvocationException ex)
                {
                    fail++;
                    Console.WriteLine($"  FAIL  {m.Name} -> {ex.InnerException?.GetType().Name}: {ex.InnerException?.Message}");
                }
            }
        }
        Console.WriteLine($"================================================");
        Console.WriteLine($"KET QUA HEADLESS TEST: {pass}/{pass + fail} PASS (FAIL: {fail})");
        Console.WriteLine($"================================================");
        return fail == 0 ? 0 : 1;
    }
}
"@ | Set-Content -Path $hostCs -Encoding UTF8

    $netMajor = $tfm.Replace("net", "")
    @"
{
  "runtimeOptions": {
    "tfm": "$tfm",
    "framework": { "name": "Microsoft.NETCore.App", "version": "$netMajor.0" }
  }
}
"@ | Set-Content -Path "$outDir\TestSuite.runtimeconfig.json" -Encoding UTF8

    $testFiles = Get-ChildItem "Assets\Tests\EditMode" -Recurse -Filter "*.cs" | ForEach-Object { "`"$($_.FullName)`"" }
    $testRsp = Join-Path $outDir "tests.rsp"
    @("-target:exe", "-out:`"$outDir\TestSuite.dll`"", "-langversion:latest", "-nologo", "-r:`"$outDir\Core.dll`"", "-r:`"$outDir\nunit.framework.dll`"", "`"$hostCs`"") + $bclRefs + $testFiles | Set-Content -Path $testRsp -Encoding UTF8
    & dotnet $csc "@$testRsp"
    if ($LASTEXITCODE -ne 0) { throw "TestSuite compilation failed!" }

    & dotnet "$outDir\TestSuite.dll"
    exit $LASTEXITCODE
}
finally {
    Pop-Location
}
