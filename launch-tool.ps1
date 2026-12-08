# 工具启动器 + 本机小服务：
# 1) 把采集文件夹的真实绝对路径交给网页（网页自己拿不到路径，Windows 知道）
# 2) 网页里点「打开文件夹」时，由这个服务直接调用资源管理器打开对应目录
# 用法：把文件夹拖到「启动工具.bat」上；或者直接双击 bat，会弹出选文件夹对话框

param(
  [string]$Target = '',
  [switch]$NoOpen
)

$ErrorActionPreference = 'Stop'

# ---- 找到同目录的工具网页 ----
$html = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.html' |
  Where-Object { $_.Name -like '*视频时长*' } | Select-Object -First 1
if (-not $html) { $html = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.html' | Select-Object -First 1 }
if (-not $html) {
  Write-Host '同目录下没找到工具网页（.html 文件）。'
  Read-Host '按回车关闭'
  exit 1
}

# ---- 确定采集根目录 ----
if ($Target -and (Test-Path -LiteralPath $Target)) {
  $item = Get-Item -LiteralPath $Target
  $root = if ($item.PSIsContainer) { $item.FullName } else { Split-Path -LiteralPath $item.FullName -Parent }
} else {
  Add-Type -AssemblyName System.Windows.Forms
  $dlg = New-Object System.Windows.Forms.FolderBrowserDialog
  $dlg.Description = '选择视频所在的采集文件夹，工具会自动记住这个路径'
  $dlg.ShowNewFolderButton = $true
  if ($dlg.ShowDialog() -ne [System.Windows.Forms.DialogResult]::OK) { exit 0 }
  $root = $dlg.SelectedPath
}
$root = $root.TrimEnd('\')

# ---- 起一个只监听本机的小服务 ----
$listener = $null
$port = 0
foreach ($p in 8765..8815) {
  try {
    $l = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $p)
    $l.Start()
    $listener = $l
    $port = $p
    break
  } catch { }
}
if (-not $listener) {
  Write-Host '没有找到可用端口，可能有别的程序占着。'
  Read-Host '按回车关闭'
  exit 1
}

function Send-Response($stream, [int]$code, [string]$body) {
  $bytes = [System.Text.Encoding]::UTF8.GetBytes($body)
  $head = "HTTP/1.1 $code OK`r`nContent-Type: application/json; charset=utf-8`r`n" +
          "Access-Control-Allow-Origin: *`r`nAccess-Control-Allow-Headers: *`r`n" +
          "Cache-Control: no-store`r`nContent-Length: $($bytes.Length)`r`nConnection: close`r`n`r`n"
  $hb = [System.Text.Encoding]::ASCII.GetBytes($head)
  $stream.Write($hb, 0, $hb.Length)
  $stream.Write($bytes, 0, $bytes.Length)
  $stream.Flush()
}

$url = 'file:///' + ($html.FullName -replace '\\', '/') + '?helper=' + $port
if (-not $NoOpen) { Start-Process $url }

Write-Host ''
Write-Host '采集路径（已自动传给网页）：' $root
Write-Host "本机服务端口：$port（只监听 127.0.0.1）"
Write-Host '这个窗口请不要关闭；关掉后网页里的「打开文件夹」就只能退回到浏览器列表方式。'
Write-Host ''

while ($true) {
  $client = $listener.AcceptTcpClient()
  try {
    $stream = $client.GetStream()
    $reader = New-Object System.IO.StreamReader($stream, [System.Text.Encoding]::ASCII)
    $requestLine = $reader.ReadLine()
    while ($true) {
      $line = $reader.ReadLine()
      if ($null -eq $line -or $line -eq '') { break }
    }
    if (-not $requestLine) { continue }

    $parts = $requestLine.Split(' ')
    $method = $parts[0]
    $rawPath = if ($parts.Length -gt 1) { $parts[1] } else { '/' }
    $pathOnly = ($rawPath -split '\?')[0]
    $query = if ($rawPath.Contains('?')) { $rawPath.Substring($rawPath.IndexOf('?') + 1) } else { '' }

    switch ($pathOnly) {
      '/ping' {
        Send-Response $stream 200 ((@{ ok = $true; root = $root; port = $port } | ConvertTo-Json -Compress))
      }
      '/state' {
        Send-Response $stream 200 ((@{ ok = $true; root = $root; html = $html.Name } | ConvertTo-Json -Compress))
      }
      '/open' {
        $p = ''
        foreach ($kv in $query.Split('&')) {
          if ($kv.StartsWith('p=')) { $p = [System.Uri]::UnescapeDataString($kv.Substring(2)) }
        }
        if (-not $p) { Send-Response $stream 400 ((@{ ok = $false; error = '没有收到路径' } | ConvertTo-Json -Compress)); break }
        if (Test-Path -LiteralPath $p -PathType Container) {
          Start-Process explorer.exe -ArgumentList ('"' + $p + '"')
          Send-Response $stream 200 ((@{ ok = $true; opened = 'folder'; path = $p } | ConvertTo-Json -Compress))
        } elseif (Test-Path -LiteralPath $p) {
          Start-Process explorer.exe -ArgumentList ('/select,"' + $p + '"')
          Send-Response $stream 200 ((@{ ok = $true; opened = 'file'; path = $p } | ConvertTo-Json -Compress))
        } else {
          Send-Response $stream 404 ((@{ ok = $false; error = '路径不存在'; path = $p } | ConvertTo-Json -Compress))
        }
      }
      default {
        Send-Response $stream 200 '{"ok":true}'
      }
    }
  } catch {
  } finally {
    try { $client.Close() } catch { }
  }
}
