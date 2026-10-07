# 普通空无人机三资源后缀

`CreateWithGroupsWeaponTailsAndEmptyDroneResources(application, chargeValidation)`复用原CreateCore，
原槽/group/CPU/PG/校准及全部逐pair final→flight→tail候选后追加pilot352、ship283、ship1271。
仅一次原AdmitWithReloadSpans；原span/offset保持，无pair亦追加。Plan旧8参构造转发内部9参标记，
原公开字段/构造不变。Scope末追加5，FailureKind末追加DroneCount；Scope0–4及默认Host保持。

只在原TailConsumption全部成功出口消费后缀，传入原session及已完成列表，不重建图/状态、
不Complete、预读用户或排空根。tail失败不尝试三根。ReadIndex是实际编号，PlanOrdinal是候选
位置；跳过reload三根后仍沿原游标读取后缀。没有span仍沿原eager路径，不称完整惰性。

352读取后先严格比较UnitId与null，真实0亦不匹配；随后按`<0 || !=Math.Truncate`拒绝为
DroneCount / EVE_DRONE_COUNT / Integral nonnegative drone control limit required.。不转换整数或
增加int上限。283/unit9、1271/unit128各即时验单位；两容量均读完才按bay→bandwidth→count
逐行验非负/有限，失败为ResourceValue / EVE_DRONE_VALUE / 实际资源id。
读取fault/unsupported仍先于单位，单位错误为Unit / EVE_UNIT / 实际key。Details/Issues保持null。

空Used为+0，Capacity保实际final原64位（含−0）；Remaining/WithinCapacity直接使用原getter。
三资源id/unit为droneBay/m3、droneBandwidth/Mbit/s、activeDrones/count，Sources分别保283、
1271、352的原read引用。每行validate成功后插在CPU/PG/calibration之后、实际硬点之前；
不假设硬点个数。后行失败只保合法前缀，不发布当前或后行，原硬点/资源不丢失。

所有后缀拒绝保原diagnostics/warnings、全部已完成final/flight/tail及真实Reads。unsupported
保无slot/value/fault的Attempt与原Capability，不加入实际Reads。值错误没有伪Attempt/slot故障。
消费者不发布用户；调用者按原PermitsUserReads一次Complete，失败封锁用户读取。
结果仍由T170通用resources/reads/failure承载，本卡不修改输出格式或默认入口。

专项测试先执行真实冻结Analyze/Compile，再执行两种新session。八已审控制加352合法单位9、
早count屏蔽后容量单位、非零容量/计数、−0、intMax/小数边界核完整资源字段/序/逐位，
拒绝核四异常字段/null。intMax+1及2^53旧完整入口在后段checked转换抛OverflowException；
本后缀仍局部成功，不把923后段转换移到913–920后缀。原异常与完整来源/运行身份留树。

session控制覆盖skip后的真实编号、partial前缀、尾部失败屏蔽、零pair、交错/独立/封闭引用、
真实unit0、资格128与独立用户129缓存边界、unsupported无伪实际read、DefaultMissing真实fault、
原diagnostics/warnings保留及旧Scope0–4。非有限源1e400在真实冻结Import阶段即拒绝，
T113亦以NonFinite拒绝，没有可执行Store/新Plan；显式记录两公开入口未执行，不绕准入伪造差分。
完整输入、控制原行/派生文件、准入Data/Plan、派生ZIP/Store、实际Core DLL/PDB哈希、
双入口完整返回/异常与前后身份保存在artifacts/T172。只作开发差分，非新approved bundle。
来源核验脚本只机器核原746文件/22回执、T113原31文件、完整获批T168成员与冻结完整SHA，
不重捕获、重建或回写原预检。相关补读路径/理由/预算记录在生成source-audit.json。

T114空drones保证不变；非空drones/fighters、458/DroneBay后段、晶体/特殊family、adapter、
五Pending、完整资格/兼容/性能/跨平台/产品、战斗/注册/保存及T201–T205/T110门控保持。
dev检查点不等于正式接受；171/172接受后默认Scope5接线由另卡完成。
