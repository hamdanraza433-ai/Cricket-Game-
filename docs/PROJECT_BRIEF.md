# TEST CRICKET — Project Brief (user spec, 2026-12-25)

Professional 3D Test Cricket game for Android, inspired by Real Cricket's depth/presentation. Original identity/assets only; no proprietary assets, branding, animations, logos or player likenesses. Temporary name: TEST CRICKET.

## Non-negotiables
- Budget strictly $0: no paid subscriptions/servers/build minutes/plugins/assets/payment methods. Free software/services/open-source/legally free assets only; work within free limits.
- All development in Muse's cloud environment. No Windows laptop, no local tools, no terminal/file tasks for the user. User only approves account permissions and installs/tests APKs on Android phone.
- Stack: Unity 6 LTS (6000.3.31f1 installed), C#, URP, Android only, Blender for procedural assets where feasible, Git/GitHub, APK deliverable.
- Pipeline proven 2026-12-25: Unity Personal license active, proof URP Android APK built in cloud for $0 (see ~/workspace/unity-cricket-pipeline/proof-build.md). Build wrapper: ~/workspace/unity-cricket-pipeline/scripts/build-android.sh. License re-activates unattended from stored sign-in; only token expiry needs user OAuth.
- GitHub: Muse GitHub App cannot create repositories (403). Local git repo exists; private GitHub repo creation + App access selection is a one-time user account action when needed. Do not block development on it.

## Vision / modes (architecture must support, build in phases)
Quick Test, Full Five-Day Test, Custom Test, Tournament, WTC-style, Practice Nets, Batting/Bowling Practice, Career. Prioritise Quick Test + Practice first.

## Authentic Test rules engine (Phase 3, design for it now)
11v11, two innings each, declaration, follow-on, new ball, overs/maidens/extras (wide/no-ball/bye/leg-bye), boundaries, strike rotation, change of ends, bowling restrictions, day/session/lunch/tea/stumps, rain/weather, pitch deterioration, draws, wins by runs/wickets/innings, ties. Automated tests for match state engine.

## Gameplay (core priority — must behave like cricket, not just look like it)
- Batting: full shot range (defence front/back, drives, pull, hook, cut, sweep, reverse sweep, late cut, lofted/controlled), timing, direction, footwork, contact/edge/miss/mistime, shot selection by delivery. No automatic boundaries.
- Bowling: fast/medium/swing/reverse/seam, off/leg/left-arm spin variants, yorker/bouncer/full/good/short, line & length control, variations, stamina/fatigue/accuracy.
- Ball physics: velocity, gravity, bounce, pitch friction, seam, swing, spin, drag, bat/player/equipment collision, ground friction, trajectory. Efficient on Android.
- Fielding: keeper, slips, gully, point, cover, mid-off/on, square leg, fine leg, third man, long-off/on, deep; custom placements; catching, ground fielding, throws, direct hits, run-outs, stumpings, boundary fielding, keeper reactions, intelligent AI.
- AI: match situation, partnerships, run rates, wickets, pitch, strengths/weaknesses, variations, fields, aggression/defence, sessions, declaration/follow-on decisions. Difficulties Beginner..Expert. Cricket logic, not randomness.

## Presentation / art / audio / UI
- One high-quality original stadium first: ground, pitch, grass/soil variation, seating, boundary rope, fictional ad boards, floodlights, scoreboard, pavilion, crowd, day/night, weather.
- Equipment: bats, red ball (white for practice), stumps, bails, helmets, gloves, pads, shoes, keeper kit, uniforms.
- Players: 11 per team, distinct appearances/heights/proportions, kits, equipment, believable animation. Free licensed models/animations where available; do not pretend procedural = professional human quality. Consistency and movement quality first.
- Animation: stances, footwork, shots, bowling run-ups/actions/follow-through, fielding/catching/throwing/keeping, running between wickets, celebrations, reactions, umpire signals, walk-on/off. Blending + IK where appropriate, no robotic transitions.
- Broadcast presentation: intro, toss, playing XI, establishing shots, scoreboard, over/partnership/batter/bowler info, wagon wheel, pitch map, trajectory, session/day summaries, result, Player of the Match. Original contextual text commentary; legally usable audio.
- UI: premium original design, strong typography/hierarchy, splash, main menu, match/team/XI selection, toss, loading, HUD, pause, stats, scorecard, summary, settings, practice. Touch controls, configurable.
- Teams/players: fictional first, data-driven (names, emblems, roles, styles, attributes, ratings, stamina, experience, form), separate from gameplay code; real teams only if licensing ever permits.
- Audio: bat/ball/stumps, crowd, boundary/wicket reactions, ambience, commentary, menu; original/free licensed; volume controls.
- Save: match/innings/stats/conditions/progress/tournament/settings; resume after closing; corruption protection.
- Graphics settings Low/Medium/High/Ultra; Android performance first: stable FPS, memory, loading, textures, materials, LOD, occlusion, crowd rendering, shadows, physics, battery. Profile, don't guess.

## Architecture
Modular: match engine, rules, batting, bowling, ball physics, fielding, AI, animation, player/team data, stadium, UI, audio, save, Android. ScriptableObjects for config data. No giant scripts. Object pooling. Automated tests for critical systems. Documentation. Third-party assets separate from original assets.

## Roadmap
- Phase 0 Infrastructure: DONE except GitHub repo (pipeline verified, proof APK delivered).
- Phase 1 Core prototype: ground, batter, bowler, ball physics, batting + bowling controls, basic fielding, basic scoring, camera, scoreboard. Playable APK.
- Phase 2 Gameplay systems: batting mechanics, bowling variations, physics refinement, fielding AI, keeper, running, dismissals.
- Phase 3 Test match engine: two innings, scorecard, sessions, five days, follow-on, declaration, draws/results, saving.
- Phase 4 AI and tactics. Phase 5 Visual production. Phase 6 Presentation. Phase 7 Optimisation/testing. Phase 8 Final delivery.

## Autonomous rules
Work independently; ask user only for secure authorisation or phone testing. Never compromise $0. Never silently change stack. No fake progress; never call unimplemented features complete. Test before moving forward. Meaningful git commits. Backups. Document decisions. Fix critical bugs before new features. Don't rewrite working systems unnecessarily. One integrated game, not disconnected demos. Investigate limitations independently first. Prioritise working gameplay and regular APK releases over documents.
