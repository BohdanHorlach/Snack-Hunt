using System;
using UnityEngine;


namespace Assets.Scripts.Items
{
    /// <summary>
    /// Рахує позу предмета за точками тримання. Чиста математика: ні Fusion, ні компонентів,
    /// тож покривається юніт-тестами.
    ///
    /// Один тримач - pivot точно суміщається з точкою тримання (як було у FollowPoint).
    /// Двоє - предмет вирівнюється по осі між їхніми точками, крен навколо цієї осі
    /// прибирається (верх предмета лишається вгорі), а позиція береться як середня
    /// похибка обох. Частковий підйом вирівнює крен так само, тож предмет, що лежав
    /// перевернутим, піднімається вже нормально і не перекидається, коли береться другий. Якщо гравці розійшлися далі за довжину предмета, грипи просто виїжджають
    /// з рук, і це видно по натягу IK: спеціально нічого клампати не треба.
    /// </summary>
    public static class CarryPoseSolver
    {
        public static bool Solve(ReadOnlySpan<CarryAnchor> anchors, out Vector3 position, out Quaternion rotation)
        {
            position = Vector3.zero;
            rotation = Quaternion.identity;

            if (anchors.Length == 0)
                return false;

            rotation = AverageRotation(anchors);

            if (anchors.Length >= 2)
            {
                // вісь перенесення у світі: від защіпки першого носія до защіпки останнього
                Vector3 worldAxis = anchors[anchors.Length - 1].HoldPosition - anchors[0].HoldPosition;

                rotation = AlignAxis(anchors, rotation, worldAxis);
                rotation = LevelRoll(rotation, worldAxis);
            }

            // позиція: середнє по всіх защіпках того, де має бути корінь предмета
            Vector3 sum = Vector3.zero;

            for (int i = 0; i < anchors.Length; i++)
                sum += anchors[i].HoldPosition - rotation * anchors[i].PivotLocalPosition;

            position = sum / anchors.Length;
            return true;
        }


        /// <summary>
        /// Частковий підйом: один кінець предмета вже в руках, другий ще лежить на землі.
        /// Предмет повертається навколо прикутої точки (pin), доки вісь pin -> хват
        /// не дивиться на руку. Якщо рука далі, ніж довжина предмета, він просто показує
        /// в її бік, а вільний кінець лишається на місці - рівно те, чого ми й хочемо.
        /// </summary>
        /// <param name="currentRotation">
        /// Поточний поворот предмета: лише стартова точка, щоб вісь довертати найкоротшим шляхом.
        /// Крен із нього НЕ береться - він вирівнюється до світового верху, інакше предмет,
        /// що лежав перевернутим, так і їхав би догори ногами.
        /// </param>
        public static bool SolvePinned(
            in CarryAnchor held,
            Vector3 pinWorldPosition,
            Vector3 pinLocalPosition,
            Quaternion currentRotation,
            out Vector3 position,
            out Quaternion rotation)
        {
            Vector3 localAxis = held.PivotLocalPosition - pinLocalPosition;
            Vector3 worldAxis = held.HoldPosition - pinWorldPosition;

            if (localAxis.sqrMagnitude < 1e-6f || worldAxis.sqrMagnitude < 1e-6f)
            {
                position = pinWorldPosition - currentRotation * pinLocalPosition;
                rotation = currentRotation;
                return false;
            }

            rotation = Quaternion.FromToRotation(currentRotation * localAxis, worldAxis) * currentRotation;

            // крутимо навколо самої осі pin -> хват, тож прикутий кінець і напрямок на руку не зсуваються
            rotation = LevelRoll(rotation, worldAxis);

            position = pinWorldPosition - rotation * pinLocalPosition;
            return true;
        }


        /// <summary>
        /// Поворот, якого хоче кожен тримач окремо, усереднений. Для одного - точний.
        /// </summary>
        private static Quaternion AverageRotation(ReadOnlySpan<CarryAnchor> anchors)
        {
            Quaternion result = DesiredRotation(anchors[0]);

            for (int i = 1; i < anchors.Length; i++)
            {
                Quaternion next = DesiredRotation(anchors[i]);

                // кватерніони q і -q - той самий поворот; без цього Slerp піде "довгою дорогою"
                if (Quaternion.Dot(result, next) < 0f)
                    next = new Quaternion(-next.x, -next.y, -next.z, -next.w);

                result = Quaternion.Slerp(result, next, 1f / (i + 1f));
            }

            return Quaternion.Normalize(result);
        }


        private static Quaternion DesiredRotation(in CarryAnchor anchor)
        {
            return anchor.HoldRotation * Quaternion.Inverse(anchor.PivotLocalRotation);
        }


        /// <summary>
        /// Доводить усереднений поворот так, щоб вісь між pivot-ами лягла точно на вісь
        /// між точками тримання. Нахил (крен) лишається від усереднення.
        /// </summary>
        private static Quaternion AlignAxis(
            ReadOnlySpan<CarryAnchor> anchors, Quaternion rotation, Vector3 worldAxis)
        {
            int last = anchors.Length - 1;
            Vector3 localAxis = anchors[last].PivotLocalPosition - anchors[0].PivotLocalPosition;

            // обидва pivot-и в одній точці або обидва носії злилися: доводити нічого
            if (localAxis.sqrMagnitude < 1e-6f || worldAxis.sqrMagnitude < 1e-6f)
                return rotation;

            return Quaternion.FromToRotation(rotation * localAxis, worldAxis) * rotation;
        }


        /// <summary>
        /// Прибирає крен предмета навколо осі перенесення: "верх" предмета доводиться
        /// якомога ближче до світового верху. Поворот у бік і нахил уздовж осі лишаються
        /// від того, де стоять носії, - крутитись у руках предмет перестає.
        ///
        /// Обертаємо саме навколо worldAxis, тому вирівнювання з AlignAxis не псується:
        /// поворот навколо осі саму вісь не зрушує.
        ///
        /// Верхом вважається локальний +Y предмета. Якщо вісь перенесення майже вертикальна,
        /// крен навколо неї не визначений - лишаємо поворот як є.
        /// </summary>
        private static Quaternion LevelRoll(Quaternion rotation, Vector3 worldAxis)
        {
            if (worldAxis.sqrMagnitude < 1e-6f)
                return rotation;

            Vector3 axis = worldAxis.normalized;
            Vector3 desiredUp = Vector3.ProjectOnPlane(Vector3.up, axis);
            Vector3 currentUp = Vector3.ProjectOnPlane(rotation * Vector3.up, axis);

            if (desiredUp.sqrMagnitude < 1e-6f || currentUp.sqrMagnitude < 1e-6f)
                return rotation;

            return Quaternion.AngleAxis(Vector3.SignedAngle(currentUp, desiredUp, axis), axis) * rotation;
        }
    }
}
