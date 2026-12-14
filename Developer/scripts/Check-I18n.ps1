param([string]$Directory=(Join-Path (Split-Path $PSScriptRoot -Parent) 'i18n'))
$ErrorActionPreference='Stop'
function Read-Locale($file) {
    $options=[System.Text.Json.JsonDocumentOptions]::new()
    $options.CommentHandling=[System.Text.Json.JsonCommentHandling]::Skip
    $options.AllowTrailingCommas=$true
    $doc=[System.Text.Json.JsonDocument]::Parse([IO.File]::ReadAllText($file.FullName),$options)
    try {
        $entries=@{}
        foreach($entry in $doc.RootElement.EnumerateObject()){
            if($entries.ContainsKey($entry.Name) -or $entry.Name -notmatch '^[a-zA-Z0-9._-]+$' -or
               $entry.Value.ValueKind -ne [System.Text.Json.JsonValueKind]::String){
                throw ("Invalid or duplicate key: "+$file.Name+" / "+$entry.Name)
            }
            $entries.Add($entry.Name,$entry.Value.GetString())
        }
        return $entries
    }finally{$doc.Dispose()}
}
function Tokens([string]$value) {
    return ([regex]::Matches($value,'\{\{\s*([a-zA-Z]+)\s*\}\}') |
       ForEach-Object {$_.Groups[1].Value.ToLowerInvariant()} | Sort-Object -Unique) -join ' '
}
$base=Read-Locale (Get-Item -LiteralPath (Join-Path $Directory 'default.json'))
if(!$base.Count){throw 'Empty English fallback.'}
foreach($file in (Get-ChildItem -LiteralPath $Directory -File -Filter '*.json')){
    if($file.Name -eq 'default.json'){continue}
    if($file.BaseName -notmatch '^[a-zA-Z][a-zA-Z0-9_-]*$'){throw ("Invalid locale filename: "+$file.Name)}
    $locale=Read-Locale $file
    if($file.Name -eq 'zh.json' -and $locale.Count -ne $base.Count){throw 'The bundled Chinese locale must cover the English baseline.'}
    foreach($key in $locale.Keys){
        if(!$base.ContainsKey($key) -or (Tokens $locale[$key]) -ne (Tokens $base[$key])){
            throw ("Unknown key or changed placeholder: "+$file.Name+" / "+$key)
        }
    }
}
"I18N_OK ($($base.Count) English keys)"
