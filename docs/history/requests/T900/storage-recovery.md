# 验证存储故障与恢复边界

完整验证遇到存盘失败时保原日志、TRX、资源回执与未完成文件；没有最终result.json不构成通过。
不修改套件、SDK、锁、审计、数值断言、捕获或逐位标准以绕过存储故障。
停止相关整树、确认空间与参考身份、恢复本树缓存和原生locked prepare后才有因复验。

## 已定位的原失败

main fce6ca3的dotnet-8555fb362e68没有result.json；result.json.tmp及第二TRX为空。
资源回执.git/validation/runs/e517d2da4d4047d3a3d1e09369d4e4a4.json记录finished及ENOSPC。
wrapper37208、child36504和相关执行进程已停止；不能补写原回执为成功。

原output.log的16377字节SHA为
5024dbec19e7e1cc635ae6ebe70ce0dc67159498dd78d6c05d7248fedc4c155e；
第一TRX的16140字节SHA为
9c71f0528d2ed989a88de812d7c566102f7186875f6f4489630c72d7a067f22c。
日志中的IOException只定位环境失败，不证明或豁免任何数值差分。

## 可恢复处理及身份

两份main生成缓存及停止T172树的包缓存曾逐件长度/SHA核同后移至
C:/Users/23779/.codex/cache-backups/NewFitlab/；已复制回原路径并逐件再核同，C备份保留。
原源码、工作树、提交、捕获、冻结参考与失败文件未删除或移动。

原T172树artifacts/T172只有1338个JSON经NTFS透明压缩，4737个成员的原字节均保留；
jsonl/zip/gz未压，完整成员/目录、长度/SHA、mtime及link count已与压缩前持久清单核同。
逻辑18972198062字节不变，报告实占从18981411392降至8670345792，减少10311065600字节。
主线artifacts/T172的944个成员、3305063917逻辑字节亦全部可读，实占1553731376字节。
主线先前压缩缺少持久prehash，只能证明自本次main-before以来身份相同，不追认缺失历史。

压缩末次曾在readonly校验中因空间归零失败；实际单样本是2字节controls.json，不是最大文件。
原失败脚本/回执不改，后继单件及完整只读补证有独立身份；统计汇总错误也保原回执。
空间随后恢复且完整校验前后稳定，原因未确证，不归因于配额、解压、外部写入或VSS。

完整补证入口为上述C根的storage-recovery-c9fb7fc9a2234c40bb53c75251e4fea2/
final-completion-cfa249db343d4603af5e37ba74aff398/receipt.json，SHA为
3001ce8c3cf9d1ce827cac04428fed11a008d9b07a46785c97d7efa8f8476ec6。
原worker-before与main-before清单、失败、全部压缩argv/log、后继流读取及元数据诊断均在同根。
worker-after清单SHA为997db43bd9045ace3f106f9c0eac39c2a9746261a96132f2c41d7dd4795603e6；
main-after清单SHA为1d63b25a4bd0617077ddb509699bcf844b87d668537f6e8744019d572ae81175。
主控已独立机器核对全部清单成员与逐件identity字段；这些只证明存储身份，不是数值验收。

## 后续工程约束

已停止且已接受的T127-1至T150-1，仅.tools/nuget-packages现可恢复归档于C根
historical-nuget-0c03ebacbff64155a9ef261688682eec；24份缓存共51600成员、6739569216字节。
全部成员长度/SHA、目录、mtime/attrs与各原清单核同，源码、树、捕获、参考、失败未搬移。
该根receipt.json保存实际卷空间，mapping.json保存精确目标、逐树清单SHA及恢复命令；
mapping SHA为c0636b3bfb68fd487867f43e2d59617cebb329520407d3b96cc6b3124e7a820d。
恢复须确认原目标不存在并核归档SHA，不覆盖现有缓存，也不把空间变化全归因于搬移。

T151-1至T170-1预选中另17份同类缓存归档于同C根的
historical-nuget-151-170-c8f40f4de74a45fab40d1a7db9119d53，36550成员、4773861528字节。
主控已逐件核全部before/after清单SHA、成员/目录、长度/SHA、mtime/attrs及当前归档身份；
17原缓存路径均absent，归档均present，逐树恢复命令在mapping.json。mapping SHA为
64e471fab0230f0c0abd6406a6ada4ee5215653bcd0eb76ac4215272902d49cc。
T156/T157未标historical，缓存原位保留；T165-1与登记树T165-5不符，严格跳过、不追其他树。
仅移动精确生成包缓存，原工作树、源码、捕获、参考、锁/审计、失败与活动T173未触。
恢复同样先核原目标不存在及完整SHA，不覆盖；该处理只证明可恢复存储身份，不是产品验收。

完整verify及新launch前检查实际卷可用空间，不能只凭一次显示推断长期容量。
只处理本项目明确生成缓存或已停树产物；保精确目标、可恢复副本及长度/SHA。
不重复盲目压缩，不引入junction绕过来源安全，不改用户全局存储、服务、页面文件或快照。
再次归零时停受影响写入并保原失败；独立有界源码准备可继续，接受与产品门控不放宽。
