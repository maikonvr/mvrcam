# Controles de áudio (mudo) e zoom digital por tile

Data: 2026-06-02
Branch: feature/mvrcam-v1
Status: aprovado (aguardando plano de implementação)

## Objetivo

Adicionar controles por câmera, em cada tile do grid, para:

- **Som (mudo on/off):** ligar/desligar o áudio do stream RTSP.
- **Zoom digital centralizado:** ampliar/reduzir a imagem no cliente (sem mover a câmera).

Ambos client-side via LibVLC/WPF. Sem ONVIF.

## Fora de escopo (decidido)

Estes itens foram explicitamente adiados e NÃO fazem parte desta iteração:

- Mover câmera (PTZ) e zoom óptico — exigem implementar o ONVIF (hoje stub). Vira spec própria.
- Microfone / áudio bidirecional (talk-back) — backchannel ONVIF/fabricante, suporte irregular.
- Slider de volume por tile (apenas mudo on/off nesta versão; volume fica no padrão).
- Pan dentro da imagem ampliada (apenas zoom centralizado).
- Persistência das preferências de áudio/zoom no banco.

## Decisões de produto

| Tema | Decisão |
| ---- | ------- |
| Áudio no grid | Livre/independente por tile (várias câmeras podem soar ao mesmo tempo). |
| Tipo de controle de som | Botão único de mudo (on/off). Volume permanece no padrão (100%). |
| Estado inicial do som | Mudo por padrão. Estado apenas da sessão atual; NÃO é lembrado/persistido. |
| Zoom | Centralizado, sem pan. Botões +/− e reset, mais scroll do mouse. |
| Layout dos controles | Barra de ícones que aparece somente no hover sobre o tile. |

## Arquitetura

Mantém o princípio atual: o `MediaPlayer` é encapsulado na `CameraStreamSession`; a View só faz attach no `VideoView`. Os controles passam pela sessão — o ViewModel nunca toca no `MediaPlayer` diretamente.

Fluxo:

```
Clique no ícone / scroll  ->  RelayCommand no CameraStreamViewModel
                          ->  ICameraStreamSession.SetMuted / SetZoom
                          ->  MediaPlayer (LibVLC)
No evento Playing         ->  sessão re-aplica estado desejado (_desiredMuted / _desiredZoom)
```

## Componentes

### 1. `ICameraStreamSession` / `CameraStreamSession`

Novos métodos na interface:

- `void SetMuted(bool muted);`
- `void SetZoom(double factor);`

Comportamento em `CameraStreamSession`:

- Guardar estado desejado em campos `_desiredMuted` e `_desiredZoom`.
- **Re-aplicar o estado desejado no evento `Playing`** do `MediaPlayer`.
  Justificativa (gotcha do LibVLC): `Mute`/zoom setados antes de o stream estar tocando podem ser ignorados; e o `MediaPlayer` é reusado entre chamadas de `Start()` (reconexão), então o estado precisa sobreviver a reconexões.
- `SetMuted`: aplica `MediaPlayer.Mute` (e mantém o desejado).
- `SetZoom`:
  - Mecanismo principal candidato: **zoom centralizado por recorte** (`CropGeometry` com região central proporcional ao fator), pois mantém a imagem preenchendo o tile e é independente de resolução.
  - Fallback: `MediaPlayer.Scale` caso o recorte não seja viável/adequado.
  - **A API exata será validada na implementação** (TDD + teste manual com stream real) antes de fixar o mecanismo. Ver "Riscos".
- Todos os comandos envoltos em try/catch com log (padrão atual da sessão). Falha de um comando nunca derruba o stream.

### 2. `CameraStreamViewModel`

- Propriedades observáveis:
  - `bool IsMuted` — inicia `true` (mudo).
  - `double ZoomFactor` — inicia `1.0`.
- Comandos (`RelayCommand`):
  - `ToggleMuteCommand` — alterna `IsMuted` e chama `session.SetMuted`.
  - `ZoomInCommand` / `ZoomOutCommand` — ajustam `ZoomFactor` com clamp e chamam `session.SetZoom`.
  - `ResetZoomCommand` — volta `ZoomFactor` a `1.0`.
- Limites de zoom: mínimo `1.0`, máximo `4.0`, passo `0.25` (ajustável). O clamp é lógica testável (não depende de LibVLC).
- Em `EnsureSession`, após criar a sessão, aplicar o estado desejado inicial (mudo = `true`, zoom = `1.0`).

### 3. `CameraTileView` (XAML + code-behind)

- **Barra de ícones no hover:** `Border` sobreposto, `Opacity=0` por padrão, animado para visível quando `IsMouseOver` (Trigger/Storyboard), consistente com o tema escuro atual.
- Ícones na barra: **Mudo/Desmutar** (glifo alterna conforme `IsMuted`), **Zoom+**, **Zoom−**, **Reset zoom**, e os atuais **Parar / Reconectar / Maximizar** reorganizados.
- Controles de mudo/zoom **habilitados apenas quando `State == Online`** (offline não faz sentido).
- **Scroll do mouse** sobre a área de vídeo dispara `ZoomInCommand` / `ZoomOutCommand`.
- Mantém o comportamento atual de duplo clique = maximizar.

## Estado e persistência

Nenhuma alteração no modelo `Camera`, no `AppDbContext` ou migrations. `IsMuted` e `ZoomFactor` são estado transiente da sessão (zeram ao reabrir a câmera).

## Tratamento de erros

- `SetMuted` / `SetZoom` com try/catch + log; falha isolada nunca derruba o stream.
- Após queda e reconexão, o estado desejado é re-aplicado automaticamente no evento `Playing`.

## Testes

### Unitários (xUnit, sem LibVLC nativo)

- Clamp do zoom: `ZoomIn`/`ZoomOut` respeitam limites 1.0–4.0 e passo; `ResetZoom` volta a 1.0.
- `ToggleMute` alterna `IsMuted` e invoca `ICameraStreamSession.SetMuted` com o valor correto (usar fake/mock da sessão).
- Estado inicial: VM nasce com `IsMuted == true` e `ZoomFactor == 1.0`; `EnsureSession` aplica o estado desejado.

### Manual

- Validar o mecanismo real de zoom (crop vs scale) num stream RTSP real.
- Mudo on/off audível.
- Re-aplicação de mudo/zoom após reconexão.
- Barra aparece/some no hover; controles desabilitados quando offline; scroll do mouse ajusta zoom.

## Riscos / Observações

1. **Mecanismo de zoom no `VideoView` nativo (HWND):** transforms WPF não afetam os pixels nativos (airspace). Por isso o zoom precisa ser feito pelo LibVLC. O candidato principal (`CropGeometry` central) precisa das dimensões do vídeo; será validado na implementação, com `MediaPlayer.Scale` como fallback.
2. **Timing de aplicação no LibVLC:** mute/zoom podem não "colar" antes do `Playing`; mitigado re-aplicando no evento `Playing`.
3. **Reconexão:** o `MediaPlayer` é reusado; o estado desejado precisa persistir entre `Start()`s — coberto pela re-aplicação no `Playing`.

## Próximos passos

Gerar plano de implementação (skill writing-plans) com tarefas em ordem, seguindo TDD onde aplicável.
