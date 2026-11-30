# Quick Effects / wrist verification checkpoint

Author URP archive compiled to Bundles/quick-effects (30 prefabs); staged in Builds/ArtPreview/quick-effects. RecoveryQuickEffects.Prepare is called before AuthoredParticleBurst caches systems. ExplosionSmoke and FuseSparks use official vfx_Smoke_01 / vfx_Sparks_01. Other authored effects retain existing behavior; this is not a blanket replacement of all VFX.

Native isolated run quick-hands-input-v3.log: smoke 15 particles, sparks 11; shaders supported; actual camera images inspected. Pool reuse retains AuthoredParticleBurst Play/Stop lifetime. Original renderer emission/rendering disabled for those two hosts. New supplier systems have no Destroy stop action and no looping.

Wrist: removed narrow overlapping sleeve tube, added double-sided wrist closure, filled UV channel to match new vertex count. Actual normal-idle.png inspected: former dark openings closed. Current glove mesh 1698 vertices, 50 bones. This is a flat closure; full forearm anatomy is not implemented.

Natural pickup NOT ACCEPTED. First test using kinematic Wrapped Plywood failed. Dynamic-filter test had no eligible prop; final test also reports missing owner/prop/mouse prerequisites. No successful natural pickup is claimed. Forced left/right finger pose and collapse/recovery checks remain separate.

Material source review: 88 Sketchfab source licenses confirmed; recovered identity still not matched universally. Official Jetpack page confirms Attribution; JulioCacko official page explicitly CC0/commercial allowed (checked 2026-11-19). Sketchfab license terms page still HTTP403; Mattress/Piano Free Standard review unresolved. Provider software notices and other file identities remain separate pending work. Current 112-entry retention register documents these distinctions.

This is an intermediate staged ArtPreview, not a completed unified acceptance package. Do not mark natural pickup or all remaining asset rights cleared. No formal saves modified; testing isolated to LocalSaves/ToonHandTest.
