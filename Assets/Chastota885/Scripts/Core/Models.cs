using System;
using System.Collections.Generic;
using UnityEngine;

namespace Chastota885
{
    public enum GameParameter { Connection, Paranoia, Battery }
    public enum ConditionOperator { Greater, GreaterOrEqual, Equal, LessOrEqual, Less }

    /// <summary>Задаёт изменение одного числового параметра.</summary>
    [Serializable]
    public sealed class EffectData
    {
        public GameParameter parameter;
        public int amount;
    }

    /// <summary>Сравнивает показатель игрока с заданным порогом.</summary>
    [Serializable]
    public sealed class ParameterCondition
    {
        public GameParameter parameter;
        public ConditionOperator operation;
        public int value;

        /// <summary>Проверяет условия по текущему состоянию игрока.</summary>
        /// <param name="state">Текущее состояние игрока.</param>
        public bool IsMet(GameState state)
        {
            int current = state.GetValue(parameter);
            switch (operation)
            {
                case ConditionOperator.Greater: return current > value;
                case ConditionOperator.GreaterOrEqual: return current >= value;
                case ConditionOperator.Equal: return current == value;
                case ConditionOperator.LessOrEqual: return current <= value;
                case ConditionOperator.Less: return current < value;
                default: return false;
            }
        }
    }

    /// <summary>Ограничивает доступ к передаче днями и предыдущими решениями.</summary>
    [Serializable]
    public sealed class SignalCondition
    {
        public int minimumDay = 1;
        public int maximumDay = 999;
        public List<string> requiredFlags = new List<string>();
        public List<string> forbiddenFlags = new List<string>();
        public List<ParameterCondition> parameterConditions = new List<ParameterCondition>();

        /// <summary>Проверяет условия по текущему состоянию игрока.</summary>
        /// <param name="state">Текущее состояние игрока.</param>
        public bool IsMet(GameState state)
        {
            if (state.CurrentDay < minimumDay || state.CurrentDay > maximumDay) return false;
            foreach (string flag in requiredFlags)
                if (!state.HasFlag(flag)) return false;
            foreach (string flag in forbiddenFlags)
                if (state.HasFlag(flag)) return false;
            foreach (ParameterCondition condition in parameterConditions)
                if (condition != null && !condition.IsMet(state)) return false;
            return true;
        }
    }

    /// <summary>Содержит частоту, содержание передачи и доступные ответы.</summary>
    [Serializable]
    public sealed class SignalData
    {
        public string id;
        public string title;
        [TextArea(3, 12)] public string body;
        public float frequency;
        public float tolerance = 0.05f;
        public string audioResourcePath;
        public SignalCondition availability = new SignalCondition();
        public List<ResponseData> responses = new List<ResponseData>();
    }

    /// <summary>Описывает реплику, её стоимость и последствия.</summary>
    [Serializable]
    public sealed class ResponseData
    {
        public string id;
        public string text;
        [Min(0)] public int batteryCost = 5;
        public List<EffectData> effects = new List<EffectData>();
        public List<string> flagsToAdd = new List<string>();
        public List<string> flagsToRemove = new List<string>();
        public string nextSignalId;
    }

    /// <summary>Содержит текст финала и условия его выбора.</summary>
    [Serializable]
    public sealed class EndingCondition
    {
        public string secretAction;
        public bool IsSecret => !string.IsNullOrEmpty(secretAction);
        public string comicSheet;
        public int comicRow;
        public string[] captions;
        public int priority;
        public bool finalDayOnly;
        public string id;
        public string title;
        [TextArea(3, 12)] public string body;
        public List<string> requiredFlags = new List<string>();
        public List<string> forbiddenFlags = new List<string>();
        public List<ParameterCondition> parameterConditions = new List<ParameterCondition>();

        /// <summary>Проверяет условия по текущему состоянию игрока.</summary>
        /// <param name="state">Текущее состояние игрока.</param>
        public bool IsMet(GameState state)
        {
            if (finalDayOnly && state.CurrentDay < GameState.LastDay) return false;
            foreach (string flag in requiredFlags)
                if (!state.HasFlag(flag)) return false;
            foreach (string flag in forbiddenFlags)
                if (state.HasFlag(flag)) return false;
            foreach (ParameterCondition condition in parameterConditions)
                if (condition != null && !condition.IsMet(state)) return false;
            return true;
        }
    }

    /// <summary>Объединяет списки передач и финалов для сериализации.</summary>
    [Serializable]
    public sealed class GameContent
    {
        public List<SignalData> signals = new List<SignalData>();
        public List<EndingCondition> endings = new List<EndingCondition>();
    }

    /// <summary>Снимок прогресса для продолжения игры после перезапуска.</summary>
    [Serializable]
    public sealed class SaveData
    {
        public float frequency = 88.5f;
        public int currentDay = 1;
        public int insomniaDay;
        public int connection = 50;
        public int paranoia = 50;
        public int battery = 100;
        public string currentSignalId;
        public string finalEndingId;
        public List<string> activeFlags = new List<string>();
        public List<string> completedSignalIds = new List<string>();
    }
}
