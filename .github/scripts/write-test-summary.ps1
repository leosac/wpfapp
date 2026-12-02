param(
	[Parameter(Mandatory = $true)]
	[string] $ResultsPath,
	[Parameter(Mandatory = $true)]
	[string] $SummaryPath
)

$ErrorActionPreference = 'Stop'
[xml] $results = Get-Content -LiteralPath $ResultsPath -Raw
$namespace = New-Object System.Xml.XmlNamespaceManager($results.NameTable)
$namespace.AddNamespace('trx', 'http://microsoft.com/schemas/VisualStudio/TeamTest/2010')
$counters = $results.SelectSingleNode('/trx:TestRun/trx:ResultSummary/trx:Counters', $namespace)
if ($null -eq $counters) {
	throw "Test counters not found in TRX report: $ResultsPath"
}

$total = [int] $counters.GetAttribute('total')
$passed = [int] $counters.GetAttribute('passed')
$failed = [int] $counters.GetAttribute('failed')
$notExecuted = [int] $counters.GetAttribute('notExecuted')

$summary = [System.Collections.Generic.List[string]]::new()
$summary.Add('## Test results')
$summary.Add('')
$summary.Add("**$passed/$total tests passed** | Failed: $failed | Not executed: $notExecuted")

$failures = $results.SelectNodes('/trx:TestRun/trx:Results/trx:UnitTestResult[@outcome="Failed"]', $namespace)
if ($failures.Count -gt 0) {
	$summary.Add('')
	$summary.Add('### Failed tests')
	foreach ($failure in $failures) {
		$name = [System.Net.WebUtility]::HtmlEncode($failure.GetAttribute('testName'))
		$messageNode = $failure.SelectSingleNode('trx:Output/trx:ErrorInfo/trx:Message', $namespace)
		$summary.Add('')
		$summary.Add("- **$name**")
		if ($null -ne $messageNode -and $messageNode.InnerText) {
			$message = [System.Net.WebUtility]::HtmlEncode($messageNode.InnerText)
			$summary.Add("  <pre>$message</pre>")
		}
	}
}

$summary | Add-Content -LiteralPath $SummaryPath -Encoding utf8
