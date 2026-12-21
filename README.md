# NewFitlab

项目已无限期暂停。项目自有代码采用 [GNU AGPL v3.0](LICENSE)（`AGPL-3.0-only`）。第三方代码、数据和游戏素材遵循各自的许可。

EVE Online 配装与战斗引擎：静态配装数值（DPS、EHP、电容、速度……）对 Pyfa 和旧引擎比对，之后是确定性的单星系战斗。

- 怎么干活：[AGENTS.md](AGENTS.md)
- 设计：[docs/ARCHITECTURE.md](docs/ARCHITECTURE.md)
- 案例与参考格式：[cases/README.md](cases/README.md)

```
python scripts/bootstrap.py   # 固定版本 .NET SDK
./ne.ps1 data                 # SDE → .cache/static
./ne.ps1 build
./ne.ps1 check
```
