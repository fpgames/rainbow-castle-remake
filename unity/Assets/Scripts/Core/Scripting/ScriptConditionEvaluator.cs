using System;
using System.Text.RegularExpressions;
using RainbowEngine.Core.State;

namespace RainbowEngine.Core.Scripting
{
    /// <summary>
    /// Evaluates original Rainbow Castle script boolean expressions:
    ///   event[102]&event[103]&!event[106]
    ///   !event[102]|!event[103]
    ///   choice=0, result=1, money>49, item[5]
    /// </summary>
    public static class ScriptConditionEvaluator
    {
        private static readonly Regex EventRegex = new Regex(@"^(!)?event\[(\d+)\]$", RegexOptions.Compiled);
        private static readonly Regex ItemRegex = new Regex(@"^(!)?item\[(\d+)\]$", RegexOptions.Compiled);

        public static bool Evaluate(string expression, GameState state)
        {
            if (string.IsNullOrWhiteSpace(expression)) return true;

            // OR splits have lower precedence than AND
            var orParts = expression.Split('|');
            foreach (var orPart in orParts)
            {
                if (EvaluateAndClause(orPart.Trim(), state))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool EvaluateAndClause(string clause, GameState state)
        {
            var andParts = clause.Split('&');
            foreach (var rawAtom in andParts)
            {
                if (!EvaluateAtom(rawAtom.Trim(), state))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool EvaluateAtom(string atom, GameState state)
        {
            if (string.IsNullOrEmpty(atom)) return true;

            var evMatch = EventRegex.Match(atom);
            if (evMatch.Success)
            {
                bool negate = evMatch.Groups[1].Success;
                int id = int.Parse(evMatch.Groups[2].Value);
                bool val = state.GetFlag(id);
                return negate ? !val : val;
            }

            var itMatch = ItemRegex.Match(atom);
            if (itMatch.Success)
            {
                bool negate = itMatch.Groups[1].Success;
                int id = int.Parse(itMatch.Groups[2].Value);
                bool has = state.GetItemCount(id) > 0;
                return negate ? !has : has;
            }

            if (atom.StartsWith("choice=", StringComparison.Ordinal))
            {
                int expected = int.Parse(atom.Substring("choice=".Length));
                return state.LastChoiceIndex == expected;
            }

            if (atom.StartsWith("result=", StringComparison.Ordinal))
            {
                int expected = int.Parse(atom.Substring("result=".Length));
                return state.LastBattleResult == expected;
            }

            if (atom.StartsWith("money>", StringComparison.Ordinal))
            {
                int threshold = int.Parse(atom.Substring("money>".Length));
                return state.Gold > threshold;
            }

            if (atom.StartsWith("money<", StringComparison.Ordinal))
            {
                int threshold = int.Parse(atom.Substring("money<".Length));
                return state.Gold < threshold;
            }

            throw new FormatException($"Unsupported script condition atom: '{atom}'");
        }
    }
}
