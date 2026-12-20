using System;
using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Одне місце хвату на предметі: куди стає предмет відносно носія і куди носій кладе руки.
    /// Легкий предмет має один слот, важкий (диван, ящик) - два.
    /// </summary>
    [Serializable]
    public struct CarrySlot
    {
        [Tooltip("Child Transform of the item that must line up with the carrier's hold point. " +
                 "Its position and rotation = how the item sits in these hands. Empty = the item root.")]
        public Transform Pivot;

        [Tooltip("Where to put the carrier's left hand (IK target). A child Transform of the item.")]
        public Transform LeftGrip;

        [Tooltip("Where to put the carrier's right hand (IK target). A child Transform of the item.")]
        public Transform RightGrip;
    }


    /// <summary>
    /// Одна "защіпка" для солвера пози: де зараз точка тримання носія
    /// і яка точка предмета має в неї потрапити.
    /// </summary>
    public readonly struct CarryAnchor
    {
        public readonly Vector3 HoldPosition;
        public readonly Quaternion HoldRotation;

        // Поза pivot-а в локальних координатах предмета. Позиція вже домножена на масштаб предмета,
        // тож солверу не треба нічого знати про scale.
        public readonly Vector3 PivotLocalPosition;
        public readonly Quaternion PivotLocalRotation;


        public CarryAnchor(
            Vector3 holdPosition,
            Quaternion holdRotation,
            Vector3 pivotLocalPosition,
            Quaternion pivotLocalRotation)
        {
            HoldPosition = holdPosition;
            HoldRotation = holdRotation;
            PivotLocalPosition = pivotLocalPosition;
            PivotLocalRotation = pivotLocalRotation;
        }
    }
}
