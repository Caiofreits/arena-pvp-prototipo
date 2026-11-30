using System.Collections.Generic;
using Arena.Core.Data;
using UnityEngine;
using UnityEngine.EventSystems;

namespace Arena.Game
{
    /// <summary>
    /// Vitrine 3D das telas fora da partida: o campeão num pedestal, longe do mapa, filmado numa textura que a tela
    /// mostra. Gira sozinho devagar, gira com o dedo e mostra os movimentos dos golpes. Só filma quando alguma tela
    /// visível usa a vitrine (câmera desligada no resto do tempo, para não pesar no celular).
    /// </summary>
    public sealed class ChampionStage
    {
        private static readonly Vector3 Origin = new Vector3(5000f, 0f, 5000f);
        private const float SpinSpeed = 22f;
        private const float PoseInterval = 2.6f;

        public RenderTexture Texture { get; private set; }
        public ChampionData Data { get; private set; }
        public bool AutoPoses = true;

        private readonly GameDatabase _db;
        private readonly Transform _stage;
        private readonly Camera _camera;
        private ChampionRig _rig;
        private readonly List<string> _poses = new List<string>();
        private float _yaw = 20f;
        private float _nextPose = 1.5f;
        private float _idleSpin;
        private int _poseIndex;
        private int _users;

        public ChampionStage(GameDatabase db, int index, int width, int height)
        {
            _db = db;
            _stage = new GameObject("Vitrine " + index).transform;
            _stage.position = Origin + new Vector3(index * 40f, 0f, 0f);
            Prims.Create(PrimitiveType.Cylinder, "Pedestal", _stage.position + Vector3.down * 0.1f,
                new Vector3(2f, 0.1f, 2f), new Color(0.2f, 0.22f, 0.3f), _stage, false);
            Prims.Create(PrimitiveType.Cylinder, "Anel do pedestal", _stage.position + Vector3.down * 0.04f,
                new Vector3(2.15f, 0.04f, 2.15f), new Color(0.94f, 0.68f, 0.24f), _stage, false);

            Texture = new RenderTexture(width, height, 16) { name = "Vitrine " + index };
            _camera = new GameObject("Câmera da vitrine").AddComponent<Camera>();
            _camera.transform.SetParent(_stage, false);
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = MenuKit.Stage;
            _camera.fieldOfView = 32f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 14f;
            _camera.targetTexture = Texture;
            _camera.enabled = false;
        }

        public void Show(ChampionData data)
        {
            if (data == Data && _rig != null) return;
            Data = data;
            if (_rig != null) Object.Destroy(_rig.gameObject);
            _rig = null;
            _poses.Clear();
            if (data == null) return;
            _rig = ChampionModel.Build(data, _stage);
            _rig.Showcase = true;
            float h = _rig.Height;
            _camera.transform.position = _stage.position + new Vector3(0f, h * 0.6f, h * 2.05f);
            _camera.transform.LookAt(_stage.position + Vector3.up * h * 0.47f);
            AddPose(data.basicAttack != null && data.basicAttack.vfx != null ? data.basicAttack.vfx.pose : null);
            if (data.abilities != null)
                foreach (var id in data.abilities) AddPose(PoseOf(_db.Ability(id)));
            AddPose(PoseOf(_db.Ability(data.special)));
            _poseIndex = 0;
            _nextPose = 1.2f;
            ApplyYaw();
        }

        private static string PoseOf(AbilityData a) => a != null && a.vfx != null ? a.vfx.pose : null;

        private void AddPose(string pose)
        {
            if (!string.IsNullOrEmpty(pose) && pose != "none") _poses.Add(pose);
        }

        /// <summary>Uma tela começou a mostrar a vitrine (contagem, para várias telas dividirem a mesma).</summary>
        public void Acquire()
        {
            _users++;
            _camera.enabled = true;
        }

        public void Release()
        {
            _users = Mathf.Max(0, _users - 1);
            if (_users == 0) _camera.enabled = false;
        }

        public void Tick(float dt)
        {
            if (!_camera.enabled || _rig == null) return;
            if (_idleSpin > 0f) _idleSpin -= dt;
            else _yaw += SpinSpeed * dt;
            ApplyYaw();
            if (!AutoPoses || _poses.Count == 0) return;
            _nextPose -= dt;
            if (_nextPose > 0f) return;
            _rig.Play(_poses[_poseIndex % _poses.Count], 0.6f);
            _poseIndex++;
            _nextPose = PoseInterval;
        }

        private void ApplyYaw()
        {
            if (_rig != null) _rig.transform.localRotation = Quaternion.Euler(0f, _yaw, 0f);
        }

        /// <summary>Arrastar o dedo gira o campeão; o giro automático volta depois de 2 s parado.</summary>
        public void Drag(float dx)
        {
            _yaw -= dx * 0.45f;
            _idleSpin = 2f;
            ApplyYaw();
        }

        /// <summary>Mostra um golpe agora (tocar numa habilidade na apresentação).</summary>
        public void PlayPose(string pose)
        {
            if (_rig == null || string.IsNullOrEmpty(pose) || pose == "none") return;
            _rig.Play(pose, 0.6f);
            _nextPose = PoseInterval * 1.5f;
        }
    }

    /// <summary>Área da tela onde arrastar o dedo gira o campeão da vitrine.</summary>
    public sealed class StageDragArea : MonoBehaviour, IDragHandler, IBeginDragHandler
    {
        public ChampionStage Stage;

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (Stage != null) Stage.Drag(e.delta.x);
        }
    }
}
