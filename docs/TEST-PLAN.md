# Release gates
- Build and publish on Windows; check WebView2 startup and graceful shutdown, firewall on private LAN, and no public network exposure.
- Demo: start a party, scan QR on two phones, sign in, switch drivers, generate laps, confirm sorted personal best and gaps, print sign, spectator view, restart, export results, end/start another party; verify old token cannot join a new party, previous drivers and laps are overwritten, only current.json remains as application-managed party storage, cancel preserves old results, and exported CSV remains untouched.
- TV: open the short /tv address on a second monitor and smart TV on the same LAN. Verify live personal bests, automatic car/track and new-party switching, current join QR, no administrative controls, and rejection of write requests without a valid invitation. Verify TV routes reject clients outside directly attached IPv4 subnets. Test actual television browser compatibility.
- Assetto Corsa original: practice/hotlap, known track/car/layout, first crossing excluded, two full laps, pit stop and handoff, invalid cuts, reset/restart, replay, pause and disconnect; compare exact milliseconds to game.
- iRacing: test drive and practice, confirm SDK shared-memory layout and YAML identity, two full laps, incident, pit handoff, reset, session change, replay, tow and disconnect; compare game lap history.
- Run with simulator under load; measure CPU and memory and compare frame time with app closed.
- Verify no phone can call host endpoints, no arbitrary HTML injection, no external data transmission, and invalid input cannot crash host.
- Confirm SDK and game terms, dependency notices, Windows signing/installer and privacy notes before public release.
