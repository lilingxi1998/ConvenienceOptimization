# 便利性优化 · ConvenienceOptimization

《戴森球计划》BepInEx 插件。在 UXAssist 的「便利性优化」页签里调整随身物品堆叠、为矿机选择全星球采集目标，或允许建筑在没有地基支撑的地方放置。

| 项目 | 信息 |
|---|---|
| 版本 | 1.0.0 |
| 作者 | [lilingxi1998](https://github.com/lilingxi1998) |
| 编写说明 | 使用 GPT 和 DEEPSEEK 编写 |
| 适配游戏 | 0.10.35.29659 |
| 依赖 | BepInEx 5.4.17、UXAssist 1.6.5（另行安装） |

## 安装

1. 退出游戏，备份存档。安装上述依赖，停用独立的 StacksizeMultiplier、StacksizeMultiplierLite、PlanetwideMining 及其他重复的堆叠功能。
2. 从 `lilingxi1998-ConvenienceOptimization-1.0.0.zip` 取出 `ConvenienceOptimization.dll`，放入游戏目录的 `BepInEx/plugins/ConvenienceOptimization/`。
3. 启动游戏，打开 UXAssist → **便利性优化**。首次启动自动生成 `BepInEx/config/lilingxi1998.plugin.ConvenienceOptimization.cfg`。发布包不覆盖已有配置。游戏内修改即时生效，手动编辑配置后需重启。

## 三个开关和一个滑块

| 设置 | 首次安装 | 配置项 |
|---|---|---|
| 物品堆叠倍率 | 关闭 | `[ItemStackMultiplier] Enabled` |
| 倍率 | 预设 10 倍，开启后生效，范围 1–100 | `[ItemStackMultiplier] Multiplier` |
| 星球采矿 | 关闭 | `[PlanetwideMining] Enabled` |
| 无需地基建造 | 关闭 | `[IgnoreGroundSupport] Enabled` |

### 物品堆叠倍率

放大玩家背包、机甲常规仓储和个人配送包的单格堆叠，不放大建筑仓储和物流站容量。取消勾选会恢复原版堆叠上限，但保留滑块数值。

**降倍率、关闭或卸载前，先把超量物品转移到有足够空间的仓库。** 插件不会自动拆分超量堆叠；降倍率后整理超量背包可能丢失物品。

### 星球采矿

开启后，普通和大型采矿机均可在无矿处手动放置或用蓝图粘贴。附近有矿时仍按原版就近绑定。

1. **直接点击矿机**打开面板，点击矿种位置的齿轮或圆框。总控面板不提供选矿入口。
2. 在九宫格里点击目标，即可绑定本星球该类型的全部有效矿脉。角标为矿脉数量，超过九项可滚动。重选同矿可补绑新矿；普通矿脉耗尽后保留库存，不自动复工。
3. 有海洋液体时，最后一格可选水或硫酸。机速与采矿科技均为 100% 时，基础产量为 1,800 件/分钟。再次选矿即可切回。

**换矿和物流**：换物品时旧产物和旧物流库存返还。大矿机首次选矿、换矿或切换矿液时，物流槽恢复建筑容量加当前本地物流科技加成，模式设为「仓储」。需要无人机取货时请重新设为「供应」。同矿补绑且物流一致时保留设置和库存。

**原油**：按各井储量计算流速和衰减，保留每井 2,500 的原版消耗下限。多井共享进度和临时槽，按每帧开始时是否少于 50 件统一决定能否生产。面板显示合计理论速度，实际输出受传送带和物流栏限制。

关闭「星球采矿」只禁止无矿空放和改选目标，已绑定矿机继续工作。蓝图、Shift 复制和重建不保存全星球选矿或抽水状态，建成后需重新选择。

### 无需地基建造

同一个开关控制手动建造和蓝图粘贴。开启后允许缺少地基支撑的建筑放置在水面等位置，鼠标提示和其余建造判定仍由游戏处理。碰撞、距离、科技、物品和地热资源要求不变。蓝图不会因缺少支撑自动补地基；蓝图自带的地基仍需消耗材料。

## 存档与卸载

插件使用原版存档字段。如果只想隐藏选矿入口，关闭「星球采矿」即可。卸载前请先转移超量堆叠、备份存档，再退出游戏并移除 DLL。

- 普通矿物和稀有矿物保留原版绑定，仍可采集。
- 水和硫酸仍可采集，但大矿机可能再次显示矿脉耗尽警告。
- 原油只采绑定列表中的第一口油井，临时槽也恢复原版判定。重新安装后，仍有效的油井可恢复多井合计采集。
- 堆叠倍率失效，卸载前请先妥善处理超量堆叠。

## 来源与致谢

堆叠功能参考 Valoneu 的 [StacksizeMultiplier](https://github.com/Valoneu/DysonSphereMods)，星球采矿参考 GoToNightmare 的 PlanetwideMining（DSP_SimpleMods）。无需地基建造来自作者此前的 NoBeltSorter 功能模块。感谢原作者及 UXAssist 项目。上游许可归原作者所有。

### PlanetwideMining — MIT License

Copyright (c) 2021 GoToNightmare

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
