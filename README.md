# WpfApp [![Build Status](https://github.com/leosac/wpfapp/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/leosac/wpfapp/actions/workflows/build.yml) [![Codacy Badge](https://app.codacy.com/project/badge/Grade/5cdb66981df544b1b798cd54de5d33d8)](https://app.codacy.com/gh/leosac/wpfapp/dashboard?utm_source=gh&utm_medium=referral&utm_content=&utm_campaign=Badge_grade)

WPF UI library for Leosac branded desktop application.

## Tests and coverage

Run the MSTest suite and collect Cobertura coverage on Windows with:

```powershell
dotnet test WpfApp.Tests\WpfApp.Tests.csproj --settings WpfApp.Tests\WpfApp.Tests.runsettings --collect:"XPlat Code Coverage"
```

Generated code is excluded from the coverage report. The report is written under `WpfApp.Tests\TestResults`.

## License

The source code of this library is distributed under the **LGPLv3** license.

