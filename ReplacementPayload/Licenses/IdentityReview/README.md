# 88项来源对应核对与署名

88份作者官方原包均通过用户登录的Sketchfab官方页面下载，归档及SHA256核验完成。未保存密码、Cookie或令牌。主菜单Asset Credits入口已编译进ArtPreview；署名HTML可离线阅读，113项记录，226条来源/许可链接。

## 核对结果

- GEOMETRY_LINK_SUPPORTED: 60
- NO_GEOMETRIC_CORRESPONDENCE_FOUND: 16
- GEOMETRY_MATCH_AMBIGUOUS: 10
- PRECISION_GEOMETRY_LINK_SUPPORTED: 2

GEOMETRY_LINK_SUPPORTED 为至少一组超过32个独特点、单一恢复网格的对应证据；不代表整个素材包全部部件通过。PRECISION项使用双向最近点容差。通用几何或多个候选不强行判为唯一来源。没有找到匹配也不自动判定侵权或禁止商用。

扫描945个恢复网格；修复了通道dimension字段标志位导致182个网格漏读的问题，全部131份几何结果已以945个网格重核。支持FBX、OBJ、blend、GLB、glTF、Collada及嵌套ZIP/RAR；4项另取官方转换GLB。

证据入口：88-source-file-review.csv / json；逐模型OfficialSources/<id>/下的acquisition、comparison与import日志；official-archives-manifest.json。每份报告列明顶点比较误差、坐标变换和限制，未将几何对应扩张为拓扑、UV、贴图、动画全部一致。

原作代码、衍生身体、动画场景及未剥离旧打包内容的权利问题不由本次模型对应核对解决。
