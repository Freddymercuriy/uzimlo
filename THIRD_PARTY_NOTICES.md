# Third-party notices

UzImlo includes the following third-party software. Each component keeps its own licence. The full
text of the MIT licence is reproduced once at the end; the copyright line of each MIT component is
given in the table. Data sources are listed in [docs/DATA_SOURCES.md](docs/DATA_SOURCES.md).

## Software shipped with the application

| Component | Version | Licence | Copyright / source |
|---|---|---|---|
| .NET runtime (self-contained) | 10.0 | MIT | © .NET Foundation and Contributors — <https://github.com/dotnet/runtime> (its own third-party notices: <https://github.com/dotnet/runtime/blob/main/THIRD-PARTY-NOTICES.TXT>) |
| Avalonia (Avalonia, Desktop, Win32, X11, Skia, HarfBuzz, Themes.Fluent …) | 12.2.1 | MIT | © .NET Foundation and Contributors — <https://github.com/AvaloniaUI/Avalonia> |
| AvaloniaEdit | 12.0.0 | MIT | © AvaloniaUI, © AlphaSierraPapa for the SharpDevelop Team — <https://github.com/AvaloniaUI/AvaloniaEdit> |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | © .NET Foundation and Contributors — <https://github.com/CommunityToolkit/dotnet> |
| SkiaSharp, libSkiaSharp | 3.119.4 | MIT | © Microsoft Corporation — <https://github.com/mono/SkiaSharp> |
| Skia (inside libSkiaSharp) | — | BSD-3-Clause | © Google Inc. — <https://skia.org> |
| HarfBuzzSharp, libHarfBuzzSharp | 8.3.1.3 | MIT | © Microsoft Corporation — <https://github.com/mono/SkiaSharp> |
| HarfBuzz (inside libHarfBuzzSharp) | — | MIT ("Old MIT") | © HarfBuzz authors — <https://github.com/harfbuzz/harfbuzz> |
| ANGLE (`av_libglesv2.dll`) | — | BSD-3-Clause | © The ANGLE Project Authors — <https://chromium.googlesource.com/angle/angle> |
| Fluent UI System Icons (37 icons, embedded as vector geometry in the interface) | 20 px regular | MIT | © 2020 Microsoft Corporation — <https://github.com/microsoft/fluentui-system-icons> |
| MicroCom.Runtime | 0.11.7 | MIT | © MicroCom contributors — <https://github.com/kekekeks/MicroCom> |
| Tmds.DBus.Protocol | 0.94.1 | MIT | © Tom Deseyn — <https://github.com/tmds/Tmds.DBus> |

## Data shipped as separate files

| File | Licence | Source |
|---|---|---|
| `data/izoh/glosses-en.tsv` (English glosses shown in Izoh) | CC BY-SA 4.0 | English Wiktionary contributors, <https://en.wiktionary.org>, extracted with Wiktextract (<https://kaikki.org/dictionary/Uzbek/>); filtered and shortened for UzImlo. This file is not covered by the UzImlo licence; it may be copied and changed under CC BY-SA 4.0 (<https://creativecommons.org/licenses/by-sa/4.0/>). |

## Build and test tools (not shipped)

xUnit.net v3 (Apache-2.0), Microsoft.NET.Test.Sdk (MIT), coverlet (MIT), Avalonia.Headless (MIT),
Inno Setup (Inno Setup licence, used to build the installer).

## MIT licence

```
Permission is hereby granted, free of charge, to any person obtaining a copy of this software and
associated documentation files (the "Software"), to deal in the Software without restriction,
including without limitation the rights to use, copy, modify, merge, publish, distribute,
sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or
substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT
NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES
OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN
CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

## BSD-3-Clause licence (Skia, ANGLE)

```
Redistribution and use in source and binary forms, with or without modification, are permitted
provided that the following conditions are met:
1. Redistributions of source code must retain the above copyright notice, this list of conditions
   and the following disclaimer.
2. Redistributions in binary form must reproduce the above copyright notice, this list of
   conditions and the following disclaimer in the documentation and/or other materials provided
   with the distribution.
3. Neither the name of the copyright holder nor the names of its contributors may be used to
   endorse or promote products derived from this software without specific prior written
   permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR
IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND
FITNESS FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR
CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER
IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF
THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```
