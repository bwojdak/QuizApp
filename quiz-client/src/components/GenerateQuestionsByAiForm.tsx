import {useState} from "react";

type Difficulty = "easy" | "medium" | "hard";
const difficultyValues: Record<Difficulty, number> = {
    easy: 0,
    medium: 1,
    hard: 2,
};
type Props = {
    onCreated: () => void;
    quizId: number;
}

function GenerateQuestionsByAiForm({quizId,onCreated}: Props) {
    const [questionTopic, setQuestionTopic] = useState<string>("")
    const [questionCount, setQuestionCount] = useState<number>(1)
    const [difficulty, setDifficulty] = useState<Difficulty>("medium")
    const [error, setError] = useState<string | null>(null)

    async function handleSubmit(e: React.FormEvent) {
        e.preventDefault()
        setError(null)
        try {
            const response = await fetch(`/api/quizzes/${quizId}/questions/generate`, {
                method: "POST",
                headers: {'Content-Type': 'application/json'},
                body: JSON.stringify({
                    topic: questionTopic,
                    questionsCount: questionCount,
                    difficulty: difficultyValues[difficulty],
                }),
            });
            if (!response.ok) throw new Error("Failed to generate");
            console.log(response.body);
            onCreated()
        } catch (err){
            console.error(err)
            setError("Failed to generate questions")
        }
    }

    return (
        <form className="generateQuestionCard" onSubmit={handleSubmit}>
            {error && <p>{error}</p>}
            <label>
                Topic
                <input
                    required
                    value={questionTopic}
                    placeholder="ex. History of Poland"
                    onChange={e => setQuestionTopic(e.target.value)}/>
            </label>
            <div className="row">
                <label>
                    Question count
                    <input
                        value={questionCount}
                        required
                        type="number"
                        min={1}
                        max={20}
                        onChange={e => setQuestionCount(Number(e.target.value))}/>
                </label>
                <div className="difficultyField">
                    Difficulty
                    <div className="difficultyOptions">
                        {(["easy", "medium", "hard"] as Difficulty[]).map(level => (
                            <button
                                key={level}
                                type="button"
                                className={difficulty === level ? "difficultyOption active" : "difficultyOption"}
                                onClick={() => setDifficulty(level)}
                            >
                                {level}
                            </button>
                        ))}
                    </div>
                </div>
            </div>

            <button type="submit">Generate questions</button>
        </form>
    )
}

export default GenerateQuestionsByAiForm;