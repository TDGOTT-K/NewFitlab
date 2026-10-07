# 补丁 oracle 的数学覆盖边界

冻结提交 d45e7547f6daba2a9d94707ac30d85b2e60b59c8 的 TargetLocking.cs:19
存在一处单参数 Math.Asinh；只读核对第 15～20 行共 676 UTF-8 字节。
当前消费以主控决定 188 与 hyperbolic-oracle-consumption.md 为准：
十二份批准数学源原字节同 assembly 编译，Asinh 机械替换，blocking_remaining 必须为空。
两份超曲源绑定 e39c86f108f11ee05f8ddc41ba467e0ec3dd3749 及批准 blob/bytes/SHA。
旧决定 153 的 Asinh 保留例外已失效；未支持调用或重载仍明确拒绝。
参考候选字段不替代主控集成接受与四套件 current 证据，也不代表完整 EVE 或跨机器等价。
