# Bundled 7-Zip engine

`x64/7z.exe` and `x64/7z.dll` are the **unmodified** 7-Zip 26.06 (x64) binaries from the
official upstream release, obtained through the npm distribution package
`7zip-bin-full@26.6.0` (registry tarball
`https://registry.npmjs.org/7zip-bin-full/-/7zip-bin-full-26.6.0.tgz`).

The distribution package describes itself as a mirror of the binaries published at
`https://github.com/ip7z/7zip/releases`, and includes the upstream `License.txt`,
`History.txt` and `readme.txt`, which are bundled alongside the binaries.

## Verification values

| File | Size | SHA-256 |
| --- | ---: | --- |
| `7z.exe` | 574,464 | `DC0493429FE28136FCB177A0E77C9875CBB3B0BFF5F2F8EEBA4DF302E98CEF76` |
| `7z.dll` | 1,897,984 | `500DB9EB17F3C21B729BA41DD02ECFE1823DA05028C7E4BA129084CC74CC364E` |

npm registry integrity for `7zip-bin-full@26.6.0`:

```
sha512-onLp0qdVXO1PRceYv1UYeC7Yr3lqowqdmBDRS9SNFPjzxnvf/+j4J3tHw6Ybpzcy1wrGDHwJEb2rP4LzBY+eAw==
```

`7z.exe i` reports:

```
7-Zip 26.06 (x64) : Copyright (c) 1999-2026 Igor Pavlov : 2026-11-06
```

The official 7-Zip console executable is not Authenticode-signed; this is expected for
official 7-Zip releases. These files are called as a separate process; ZipMate's own
code is not linked against 7-Zip source code.

## License

7-Zip is distributed under the GNU LGPL plus the unRAR restriction. See `x64/License.txt`
(and `packaging/LICENSES/7-Zip-License.txt` in the repository) for the complete text.
